using System;
using System.IO;
using Unity.Collections;
using UnityEngine;

namespace Zeldexile.Gameplay
{
    // Optional addition to -zxshot sequences. Export the actual game mix
    // alongside fixed-step frames, independently of disk and encoding speed.
    internal sealed class CaptureMix : IDisposable
    {
        private BinaryWriter _file;
        private readonly int _channels, _rate;
        private byte[] _bytes;
        private bool _running;

        internal CaptureMix(string stem)
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-zxmix") < 0) return;
            _rate = AudioSettings.outputSampleRate;
            _channels = AudioSettings.speakerMode switch
            {
                AudioSpeakerMode.Mono => 1,
                AudioSpeakerMode.Quad => 4,
                AudioSpeakerMode.Surround => 5,
                AudioSpeakerMode.Mode5point1 => 6,
                AudioSpeakerMode.Mode7point1 => 8,
                _ => 2
            };
            if (_rate < 1 || !AudioRenderer.Start())
            {
                Debug.LogWarning("Game audio capture unavailable.");
                return;
            }
            _running = true;
            try
            {
                _file = new BinaryWriter(File.Create(stem + ".wav"));
                _file.Write(new byte[44]);
            }
            catch
            {
                AudioRenderer.Stop();
                _running = false;
                throw;
            }
        }

        internal void Render(bool save)
        {
            if (!_running) return;
            int length = AudioRenderer.GetSampleCountForCaptureFrame() * _channels;
            if (length == 0) return;
            using var samples = new NativeArray<float>(length, Allocator.Temp);
            if (!AudioRenderer.Render(samples))
            {
                Debug.LogWarning("Audio frame unavailable.");
                Dispose();
                return;
            }
            if (!save) return;
            if (_bytes == null || _bytes.Length < length * 2) _bytes = new byte[length * 2];
            for (int i = 0; i < length; i++)
            {
                int sample = Mathf.RoundToInt(Mathf.Clamp(samples[i], -1f, 1f) * 32767f);
                _bytes[i*2] = (byte)(sample & 255);
                _bytes[i*2+1] = (byte)((sample >> 8) & 255);
            }
            _file.Write(_bytes, 0, length * 2);
        }

        public void Dispose()
        {
            if (!_running) return;
            _running = false;
            AudioRenderer.Stop();
            using var output = _file;
            int bytes = (int)output.BaseStream.Length - 44;
            output.Seek(0, SeekOrigin.Begin);
            output.Write(0x46464952); // RIFF
            output.Write(36 + bytes);
            output.Write(0x45564157); // WAVE
            output.Write(0x20746D66); // fmt
            output.Write(16);
            output.Write((short)1);
            output.Write((short)_channels);
            output.Write(_rate);
            output.Write(_rate * _channels * 2);
            output.Write((short)(_channels * 2));
            output.Write((short)16);
            output.Write(0x61746164); // data
            output.Write(bytes);
            Debug.Log($"Game mix: {_channels} channels at {_rate} Hz, {bytes / (2 * _channels)} samples.");
        }
    }
}
