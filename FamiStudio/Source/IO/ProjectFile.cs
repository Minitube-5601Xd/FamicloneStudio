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
                // Always the oldest format that has everything the project uses : the official one if it
                // doesn't use anything from FamiStudio: Dream Update.
                var version =
                    project.UsesUm5100Expansion || project.UsesTsp50C04Expansion ? Project.DreamUpdateVersion :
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
                var buffer = serializer.GetBuffer();

                using (var stream = File.Create(filename))
                {
                    stream.Write(BitConverter.GetBytes(MagicNumber), 0, 4);
                    stream.Write(BitConverter.GetBytes(version), 0, 4);

                    buffer = Compression.CompressBytes(buffer, CompressionLevel.Optimal);
                    stream.Write(buffer, 0, buffer.Length);
                    stream.Flush();
                    stream.Close();

                    project.Filename = filename;

                    return true;
                }
            }
#if !DEBUG
            catch
            {
                return false;
            }
#endif
        }
    }
}
