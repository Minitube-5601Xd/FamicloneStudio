using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace FamiStudio
{
    // FamicloneStudio : the samples converted for the ADPCM and speech chips. Converting them well is slow (a song with many of them took
    // more than 10 seconds to start), so what is already done is kept, by content : it doesn't matter if the sample comes from another copy
    // of the project, from an undo, or from the last time that the song was open, because it's also kept in a folder.
    public static class ConvertedSampleCache
    {
        private const long MaxMemory    = 64 * 1024 * 1024;
        private const long MaxDisk      = 64 * 1024 * 1024;
        private const int  MinDiskTime  = 15; // In ms. What is converted faster than this isn't worth a file.
        private const int  HeaderSize   = 16;
        private const uint HeaderMagic  = 0x31435346; // FSC1
        private const string Extension  = ".sample";

        private class Entry
        {
            public Lazy<object> Data;
            public long Size;
            public long LastUse;
        }

        private static readonly Dictionary<(Guid content, int format), Entry> entries = new Dictionary<(Guid, int), Entry>();
        private static long memory;
        private static long useCounter;
        private static volatile string folder;

        // "format" has everything that changes the result, besides the sound itself. If another thread is already converting the same thing,
        // this waits for it.
        public static T Get<T>(short[] pcm, int format, Func<short[], T> encode) where T : class
        {
            var key = (GetHash(MemoryMarshal.AsBytes(pcm.AsSpan())), format);
            Entry entry;

            lock (entries)
            {
                if (!entries.TryGetValue(key, out entry))
                {
                    entry = new Entry();
                    entry.Data = new Lazy<object>(() => LoadOrEncode(key, pcm, encode));
                    entries.Add(key, entry);
                }

                entry.LastUse = ++useCounter;
            }

            try
            {
                var data = (T)entry.Data.Value;

                lock (entries)
                {
                    if (entry.Size == 0 && entries.TryGetValue(key, out var current) && current == entry)
                    {
                        entry.Size = GetBytes(data).Length + 64;
                        memory += entry.Size;
                        TrimMemory();
                    }
                }

                return data;
            }
            catch
            {
                // Don't remember the error.
                lock (entries)
                {
                    if (entries.TryGetValue(key, out var current) && current == entry)
                        entries.Remove(key);
                }

                throw;
            }
        }

        // Without this, it only works in memory.
        public static void UseFolder(string path)
        {
            folder = path;
            Task.Run(() => TrimFolder(path));
        }

        private static T LoadOrEncode<T>((Guid content, int format) key, short[] pcm, Func<short[], T> encode) where T : class
        {
            var filename = GetFilename(key);

            if (filename != null && TryLoad<T>(filename, out var data))
                return data;

            var time = Stopwatch.StartNew();
            data = encode(pcm);

            if (filename != null && data != null && time.ElapsedMilliseconds >= MinDiskTime)
                Save(filename, data);

            return data;
        }

        private static void TrimMemory()
        {
            if (memory <= MaxMemory)
                return;

            foreach (var e in entries.Where(e => e.Value.Size > 0).OrderBy(e => e.Value.LastUse).ToArray())
            {
                if (memory <= MaxMemory * 3 / 4)
                    break;

                memory -= e.Value.Size;
                entries.Remove(e.Key);
            }
        }

        private static Guid GetHash(ReadOnlySpan<byte> bytes)
        {
            Span<byte> hash = stackalloc byte[32];
            SHA256.HashData(bytes, hash);
            return new Guid(hash.Slice(0, 16));
        }

        private static ReadOnlySpan<byte> GetBytes(object data)
        {
            switch (data)
            {
                case byte[]   bytes: return bytes;
                case ushort[] words: return MemoryMarshal.AsBytes(words.AsSpan());
            }

            Debug.Assert(data == null);
            return default;
        }

        // The name depends on the version of the app too (this ID changes when any of its code does), so a better converter never finds the
        // work of an older one.
        private static string GetFilename((Guid content, int format) key)
        {
            var path = folder;
            if (path == null)
                return null;

            Span<byte> id = stackalloc byte[36];
            typeof(ConvertedSampleCache).Module.ModuleVersionId.TryWriteBytes(id);
            key.content.TryWriteBytes(id.Slice(16));
            BitConverter.TryWriteBytes(id.Slice(32), key.format);

            return Path.Combine(path, GetHash(id).ToString("N") + Extension);
        }

        // Header : magic number, type, and a check of the data, 8 bytes. A broken file is like no file.
        private static byte[] CreateHeader(Type type, ReadOnlySpan<byte> bytes)
        {
            var header = new byte[HeaderSize];
            BitConverter.TryWriteBytes(header, HeaderMagic);
            BitConverter.TryWriteBytes(header.AsSpan(4), type == typeof(ushort[]) ? 2 : 1);
            GetHash(bytes).ToByteArray().AsSpan(0, 8).CopyTo(header.AsSpan(8));
            return header;
        }

        private static bool TryLoad<T>(string filename, out T data) where T : class
        {
            data = null;

            try
            {
                if (!File.Exists(filename))
                    return false;

                var file = File.ReadAllBytes(filename);
                if (file.Length <= HeaderSize)
                    return false;

                var bytes = file.AsSpan(HeaderSize);
                if (!file.AsSpan(0, HeaderSize).SequenceEqual(CreateHeader(typeof(T), bytes)))
                    return false;

                if (typeof(T) == typeof(ushort[]))
                    data = MemoryMarshal.Cast<byte, ushort>(bytes).ToArray() as T;
                else
                    data = bytes.ToArray() as T;

                File.SetLastWriteTimeUtc(filename, DateTime.UtcNow); // The oldest ones are deleted first.
            }
            catch
            {
                // It will be converted again.
            }

            return data != null;
        }

        private static void Save(string filename, object data)
        {
            var temp = filename + "." + Guid.NewGuid().ToString("N") + ".tmp";

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(filename));

                using (var file = File.Create(temp))
                {
                    var bytes = GetBytes(data);
                    file.Write(CreateHeader(data.GetType(), bytes));
                    file.Write(bytes);
                }

                File.Move(temp, filename, true);
            }
            catch
            {
                // The disk is full, or the folder can't be written. Nothing is lost, only time.
                try { File.Delete(temp); } catch { }
            }
        }

        private static void TrimFolder(string path)
        {
            try
            {
                if (!Directory.Exists(path))
                    return;

                var size = 0L;

                foreach (var file in new DirectoryInfo(path).GetFiles("*" + Extension + "*").OrderByDescending(f => f.LastWriteTimeUtc))
                {
                    var unfinished = file.Name.EndsWith(".tmp") && file.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-1);

                    size += file.Length;
                    if (size > MaxDisk || unfinished)
                        file.Delete();
                }
            }
            catch
            {
                // The next time.
            }
        }
    }
}
