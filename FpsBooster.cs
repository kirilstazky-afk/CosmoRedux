using System;
using System.Diagnostics;

namespace ROBRUNRedux
{
    public class FpsBooster
    {
        private readonly Stopwatch _sw = Stopwatch.StartNew();
        private double _lastRenderMs = -1000;
        private int _frames;
        private double _fpsWindowStartMs;

        public float ElapsedSeconds => (float)_sw.Elapsed.TotalSeconds;
        public int CurrentOverlayFps { get; private set; } = 60;

        public bool CanRender(int targetFps)
        {
            targetFps = Math.Clamp(targetFps, 10, 60);
            double minIntervalMs = 1000.0 / targetFps;
            double now = _sw.Elapsed.TotalMilliseconds;

            if (now - _lastRenderMs < minIntervalMs)
                return false;

            _lastRenderMs = now;
            return true;
        }

        public void MarkFrame(double nowMs)
        {
            _frames++;
            if (_fpsWindowStartMs == 0)
                _fpsWindowStartMs = nowMs;

            double elapsed = nowMs - _fpsWindowStartMs;
            if (elapsed >= 1000.0)
            {
                CurrentOverlayFps = (int)Math.Round(_frames * 1000.0 / elapsed);
                _frames = 0;
                _fpsWindowStartMs = nowMs;
            }
        }
    }
}
