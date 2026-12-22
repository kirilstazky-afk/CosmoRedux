namespace ROBRUNRedux
{
    public class AppSettings
    {
        public bool EnableCustomSky { get; set; } = true;
        public bool EnableGammaControl { get; set; } = true;
        public double CloudDensity { get; set; } = 45;
        public double ParallaxSpeed { get; set; } = 25;
        public double GammaBrightness { get; set; } = 0.88;
        public double BlueShift { get; set; } = 8;
        public int OverlayFps { get; set; } = 30;
        public bool DuckExternalAudio { get; set; } = false;
        public double SkyMaxScreenRatio { get; set; } = 0.55;
    }
}
