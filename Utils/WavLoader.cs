using System;
using System.Text;
using UnityEngine;

namespace PortalGun.Utils
{
    internal static class WavLoader
    {
        private const int FormatPcm = 1;
        private const int FormatFloat = 3;
        private const int FormatExtensible = 0xFFFE;

        public static AudioClip FromBytes(byte[] data, string name)
        {
            if (data == null || data.Length < 12 || Tag(data, 0) != "RIFF" || Tag(data, 8) != "WAVE")
            {
                PortalGunMod.LogInfo($"[Sound] {name}: not a WAV file");
                return null;
            }

            int format = 0, channels = 0, sampleRate = 0, bits = 0;
            int dataStart = -1, dataLength = 0;

            int position = 12;
            while (position + 8 <= data.Length)
            {
                string chunkId = Tag(data, position);
                int chunkSize = BitConverter.ToInt32(data, position + 4);
                int chunkStart = position + 8;
                if (chunkSize < 0 || chunkStart + chunkSize > data.Length)
                    chunkSize = data.Length - chunkStart;

                if (chunkId == "fmt ")
                {
                    format = BitConverter.ToUInt16(data, chunkStart);
                    channels = BitConverter.ToUInt16(data, chunkStart + 2);
                    sampleRate = BitConverter.ToInt32(data, chunkStart + 4);
                    bits = BitConverter.ToUInt16(data, chunkStart + 14);
                    if (format == FormatExtensible && chunkSize >= 26)
                        format = BitConverter.ToUInt16(data, chunkStart + 24);
                }
                else if (chunkId == "data")
                {
                    dataStart = chunkStart;
                    dataLength = chunkSize;
                    break;
                }

                position = chunkStart + chunkSize + (chunkSize & 1);
            }

            if (dataStart < 0 || channels == 0 || bits == 0)
            {
                PortalGunMod.LogInfo($"[Sound] {name}: broken WAV (no fmt/data)");
                return null;
            }

            float[] samples = Decode(data, dataStart, dataLength, format, bits);
            if (samples == null)
            {
                PortalGunMod.LogInfo($"[Sound] {name}: unsupported WAV (format {format}, {bits} bit) — re-export as 16-bit PCM");
                return null;
            }

            AudioClip clip = AudioClip.Create(name, samples.Length / channels, channels, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static float[] Decode(byte[] data, int start, int length, int format, int bits)
        {
            int bytesPerSample = bits / 8;
            int count = length / bytesPerSample;
            var samples = new float[count];

            if (format == FormatPcm && bits == 8)
            {
                for (int i = 0; i < count; i++)
                    samples[i] = (data[start + i] - 128) / 128f;
            }
            else if (format == FormatPcm && bits == 16)
            {
                for (int i = 0; i < count; i++)
                    samples[i] = BitConverter.ToInt16(data, start + i * 2) / 32768f;
            }
            else if (format == FormatPcm && bits == 24)
            {
                for (int i = 0; i < count; i++)
                {
                    int p = start + i * 3;
                    int value = data[p] | (data[p + 1] << 8) | ((sbyte)data[p + 2] << 16);
                    samples[i] = value / 8388608f;
                }
            }
            else if (format == FormatPcm && bits == 32)
            {
                for (int i = 0; i < count; i++)
                    samples[i] = BitConverter.ToInt32(data, start + i * 4) / 2147483648f;
            }
            else if (format == FormatFloat && bits == 32)
            {
                for (int i = 0; i < count; i++)
                    samples[i] = BitConverter.ToSingle(data, start + i * 4);
            }
            else
            {
                return null;
            }

            return samples;
        }

        private static string Tag(byte[] data, int position) => Encoding.ASCII.GetString(data, position, 4);
    }
}