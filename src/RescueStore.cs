using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace QingRunEyeCare
{
    internal sealed class RescueSnapshot
    {
        internal long BootMarker;
        internal DateTime CreatedUtc;
        internal Dictionary<string, ushort[]> Baselines =
            new Dictionary<string, ushort[]>(StringComparer.OrdinalIgnoreCase);
    }

    internal static class RescueStore
    {
        private const int Magic = 0x51525331;
        private const int Version = 1;
        private const int MaxDisplays = 32;
        private const int RampLength = 768;

        internal static string FilePath
        {
            get { return Path.Combine(AppSettings.DataDirectory, "rescue.dat"); }
        }

        internal static bool Exists
        {
            get { return File.Exists(FilePath); }
        }

        internal static long CurrentBootMarker()
        {
            DateTime boot = DateTime.UtcNow.Subtract(
                TimeSpan.FromMilliseconds((double)NativeMethods.GetTickCount64()));
            double fiveMinuteBlocks = boot.Ticks / (double)(TimeSpan.TicksPerMinute * 5L);
            return (long)Math.Round(fiveMinuteBlocks) * TimeSpan.TicksPerMinute * 5L;
        }

        internal static void Save(Dictionary<string, ushort[]> baselines)
        {
            if (baselines == null || baselines.Count == 0 || baselines.Count > MaxDisplays)
            {
                throw new InvalidOperationException("没有可保存的显示器原始色彩数据。");
            }

            Directory.CreateDirectory(AppSettings.DataDirectory);
            string temporary = FilePath + ".tmp";

            using (FileStream stream = File.Create(temporary))
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(Magic);
                writer.Write(Version);
                writer.Write(CurrentBootMarker());
                writer.Write(DateTime.UtcNow.Ticks);
                writer.Write(baselines.Count);
                foreach (KeyValuePair<string, ushort[]> pair in baselines)
                {
                    if (!IsValidDeviceName(pair.Key) || pair.Value == null || pair.Value.Length != RampLength)
                    {
                        throw new InvalidDataException("显示器色彩数据格式无效。");
                    }

                    writer.Write(pair.Key);
                    for (int i = 0; i < RampLength; i++)
                    {
                        writer.Write(pair.Value[i]);
                    }
                }

                writer.Flush();
                stream.Flush(true);
            }

            if (File.Exists(FilePath))
            {
                File.Replace(temporary, FilePath, null);
            }
            else
            {
                File.Move(temporary, FilePath);
            }
        }

        internal static RescueSnapshot Load()
        {
            using (FileStream stream = File.OpenRead(FilePath))
            using (BinaryReader reader = new BinaryReader(stream))
            {
                if (reader.ReadInt32() != Magic || reader.ReadInt32() != Version)
                {
                    throw new InvalidDataException("恢复数据版本无效。");
                }

                RescueSnapshot snapshot = new RescueSnapshot();
                snapshot.BootMarker = reader.ReadInt64();
                long ticks = reader.ReadInt64();
                if (ticks <= 0 || ticks > DateTime.MaxValue.Ticks)
                {
                    throw new InvalidDataException("恢复数据时间无效。");
                }
                snapshot.CreatedUtc = new DateTime(ticks, DateTimeKind.Utc);

                int count = reader.ReadInt32();
                if (count <= 0 || count > MaxDisplays)
                {
                    throw new InvalidDataException("显示器数量无效。");
                }

                for (int display = 0; display < count; display++)
                {
                    string name = reader.ReadString();
                    if (!IsValidDeviceName(name) || snapshot.Baselines.ContainsKey(name))
                    {
                        throw new InvalidDataException("显示器标识无效。");
                    }

                    ushort[] ramp = new ushort[RampLength];
                    for (int i = 0; i < RampLength; i++)
                    {
                        ramp[i] = reader.ReadUInt16();
                    }
                    RampValidation.Validate(ramp);
                    snapshot.Baselines[name] = ramp;
                }

                if (stream.Position != stream.Length)
                {
                    throw new InvalidDataException("恢复数据包含多余内容。");
                }

                return snapshot;
            }
        }

        internal static bool Delete()
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    if (File.Exists(FilePath))
                    {
                        FileAttributes attributes = File.GetAttributes(FilePath);
                        if ((attributes & FileAttributes.ReadOnly) != 0)
                        {
                            File.SetAttributes(FilePath, attributes & ~FileAttributes.ReadOnly);
                        }
                        File.Delete(FilePath);
                    }
                    if (!File.Exists(FilePath))
                    {
                        return true;
                    }
                }
                catch
                {
                }

                if (attempt < 2)
                {
                    Thread.Sleep(60);
                }
            }
            return !File.Exists(FilePath);
        }

        private static bool IsValidDeviceName(string name)
        {
            return !string.IsNullOrWhiteSpace(name)
                && name.Length <= 64
                && name.StartsWith(@"\\.\DISPLAY", StringComparison.OrdinalIgnoreCase);
        }
    }

    internal static class RampValidation
    {
        internal const int Length = 768;

        internal static void Validate(ushort[] ramp)
        {
            if (ramp == null || ramp.Length != Length)
            {
                throw new InvalidDataException("显示器色彩曲线长度无效。");
            }

            for (int channel = 0; channel < 3; channel++)
            {
                int offset = channel * 256;
                int previous = -1;
                for (int i = 0; i < 256; i++)
                {
                    int value = ramp[offset + i];
                    if (value < previous)
                    {
                        throw new InvalidDataException("显示器色彩曲线不是单调递增。");
                    }
                    previous = value;
                }
            }
        }
    }
}
