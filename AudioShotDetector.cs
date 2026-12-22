using System;
using System.Diagnostics;
using NAudio.Wave;

namespace ROBRUNRedux
{
    public class AudioShotDetector : IDisposable
    {
        private WasapiLoopbackCapture _capture;
        private long _lastShotTick;
        private bool _running;

        public float LastRms { get; private set; }

        public void Start()
        {
            if (_running) return;
            try
            {
                _capture = new WasapiLoopbackCapture();
                _capture.DataAvailable += OnData;
                _capture.StartRecording();
                _running = true;
            }
            catch
            {
                _running = false;
            }
        }

        private void OnData(object sender, WaveInEventArgs e)
        {
            if (!_running || e.BytesRecorded == 0 || _capture == null) return;

            try
            {
                var fmt = _capture.WaveFormat;
                double sum = 0;
                int count = 0;

                if (fmt.Encoding == WaveFormatEncoding.IeeeFloat && fmt.BitsPerSample == 32)
                {
                    for (int i = 0; i + 3 < e.BytesRecorded; i += 4)
                    {
                        float sample = BitConverter.ToSingle(e.Buffer, i);
                        sum += sample * sample;
                        count++;
                    }
                }
                else if (fmt.BitsPerSample == 16)
                {
                    for (int i = 0; i + 1 < e.BytesRecorded; i += 2)
                    {
                        short s = BitConverter.ToInt16(e.Buffer, i);
                        double v = s / 32768.0;
                        sum += v * v;
                        count++;
                    }
                }

                if (count == 0) return;

                double rms = Math.Sqrt(sum / count);
                LastRms = (float)rms;

                double threshold = AppSettings.Current.TracerAudioThreshold;
                if (threshold < 0.02) threshold = 0.02;

                if (rms >= threshold)
                    _lastShotTick = Environment.TickCount64;
            }
            catch { }
        }

        public bool WasShotRecently(int windowMs = 70)
        {
            long now = Environment.TickCount64;
            return _lastShotTick > 0 && now - _lastShotTick <= windowMs;
        }

        public void Dispose()
        {
            _running = false;
            try
            {
                if (_capture != null)
                {
                    _capture.DataAvailable -= OnData;
                    _capture.StopRecording();
                    _capture.Dispose();
                    _capture = null;
                }
            }
            catch { }
        }
    }
}
