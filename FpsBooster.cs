using System;
using System.Diagnostics;

namespace ROBRUNRedux
{
    public class FpsBooster
    {
        private readonly Stopwatch _sw = Stopwatch.StartNew();
        private double _lastRenderMs = -1000;

        public float ElapsedSeconds => (float)_sw.Elapsed.TotalSeconds;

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
    }
}
