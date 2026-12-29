using System;
using System.IO;
using System.IO.Compression;

namespace FamiStudio
{
    public class ProjectFile
    {
        const uint MagicNumber = 0x21534D46; // FMS!

        public Project Load(string filename)
        {
#if !DEBUG
            try
#endif
            {
                using (var stream = File.OpenRead(filename))
                {
                    var data = new byte[4];
                    stream.Read(data, 0, 4);
                    if (BitConverter.ToUInt32(data, 0) != MagicNumber)
                    {
                        stream.Close();
                        return null;
                    }

                    stream.Read(data, 0, 4);
                    int loadVersion = BitConverter.ToInt32(data, 0);

                    if (loadVersion > Project.OfficialVersion && (loadVersion < Project.PcmEditionVersion || loadVersion > Project.DreamUpdateVersion))
                    {
                        Log.LogMessage(LogSeverity.Error, $"File version ({loadVersion}) is more recent than this version of FamiStudio ({Project.OfficialVersion}).");
                        return null;
                    }

                    var buffer = new byte[stream.Length - stream.Position];
                    stream.Read(buffer, 0, buffer.Length);
                    buffer = Compression.DecompressBytes(buffer);

                    var project = new Project();
                    var serializer = new ProjectLoadBuffer(project, buffer, loadVersion);
#if !DEBUG
                    try
#endif
                    {
                        project.Serialize(serializer);
                    }
#if !DEBUG
                    catch
                    {
                        Log.LogMessage(LogSeverity.Error, $"Project file appears to be corrupted. Files created in development versions or forks are not compatible.");
                        return null;
                    }
#endif
                    project.Filename = filename;
                    project.ValidateIntegrity();
                    return project;
                }
            }
#if !DEBUG
            catch
            {
                return null;
            }
#endif
        }

        public bool Save(Project project, string filename)
        {
#if !DEBUG
            try
#endif
            {
                // FamicloneStudio : everything is ready before touching the file, an error can't leave half a song.
                var buffer = SerializeProject(project, out var version);
                WriteProject(filename, buffer, version);

                project.Filename = filename;

                return true;
            }
#if !DEBUG
            catch
            {
                return false;
            }
#endif
        }

        public static byte[] SerializeProject(Project project, out int version)
        {
            // Always the oldest format that has everything the project uses : the official one if it
            // doesn't use anything from FamiStudio: Dream Update.
            version =
                project.Instruments.Exists(i => i.IsFromSynth) ? Project.DreamUpdateVersion :
                project.Samples.Exists(s => s.CleanDpcm) ? Project.DreamUpdate13Version :
                project.UsesMxm1Expansion ? Project.DreamUpdate12Version :
                (project.UsesPolyDpcmExpansion && project.PolyDpcmVoices != PolyDpcmMixer.DefaultVoices) || (project.UsesVt369Expansion && project.Vt369Mix == Vt369Apu.Mix16BitsX2) ? Project.DreamUpdate11Version :
                project.UsesPolyDpcmExpansion || project.ConsoleSound != ConsoleSoundType.Original || (project.UsesUpd7756Expansion && project.Upd7756CartridgeLevel) || (project.UsesAsderExpansion && project.AsderBoard) ? Project.DreamUpdate10Version :
                project.UsesUm5100Expansion || project.UsesTsp50C04Expansion ? Project.DreamUpdate9Version :
                project.UsesAsderExpansion || project.UsesDripGameExpansion ? Project.DreamUpdate8Version :
                project.UsesCf4DacExpansion || project.UsesTms5220Expansion ? Project.DreamUpdate7Version :
                project.UsesWr550400Expansion || (project.UsesMsm6585Expansion && !project.Msm6585Filter) ? Project.DreamUpdate6Version :
                project.UsesAdpcm3BitExpansion || (project.UsesM50805Expansion && project.M50805Circuit) ? Project.DreamUpdate5Version :
                project.UsesVt32Expansion || project.UsesM50805Expansion || (project.UsesVt369Expansion && (project.Vt369Rate != Vt369Apu.DefaultRate || project.Vt369Mix != Vt369Apu.Mix16Bits)) ? Project.DreamUpdate4Version :
                project.UsesYm2413Expansion || project.UsesVt369Expansion || (project.UsesVT02Expansion && project.Vt02PcmDma) ? Project.DreamUpdate3Version :
                project.UsesUpd7756Expansion || project.UsesMsm6585Expansion || project.UsesMmc5Pcm ? Project.DreamUpdate2Version :
                project.UsesVT02Expansion ? Project.DreamUpdate1Version :
                project.UsesPcm ? Project.PcmEditionVersion : Project.OfficialVersion;
            var serializer = new ProjectSaveBuffer(project, ProjectBufferFlags.None, version);
            project.Serialize(serializer);
            return serializer.GetBuffer();
        }

        // Writes a new file and then puts it in the place of the old one. If the computer dies or the disk gets full in
        // the middle, the old one is still there.
        public static void WriteProject(string filename, byte[] buffer, int version)
        {
            var tempFilename = filename + ".saving";

            using (var stream = new MemoryStream())
            {
                stream.Write(BitConverter.GetBytes(MagicNumber), 0, 4);
                stream.Write(BitConverter.GetBytes(version), 0, 4);

                buffer = Compression.CompressBytes(buffer, CompressionLevel.Optimal);
                stream.Write(buffer, 0, buffer.Length);
                buffer = stream.ToArray();
            }

            try
            {
                File.WriteAllBytes(tempFilename, buffer);
            }
            catch (UnauthorizedAccessException)
            {
                // A folder where files can be changed, but not created.
                File.WriteAllBytes(filename, buffer);
                return;
            }
            catch
            {
                try { File.Delete(tempFilename); } catch { }
                throw;
            }

            try
            {
                File.Move(tempFilename, filename, true);
            }
            catch
            {
                // Somebody has the old one open. Maybe it can still be written.
                File.Delete(tempFilename);
                File.WriteAllBytes(filename, buffer);
            }
        }
    }
}
