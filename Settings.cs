namespace ROBRUNRedux
{
    public class AppSettings
    {
        public static AppSettings Current { get; set; } = new AppSettings();

        public int SkyPreset { get; set; } = 0; // 0 Cosmo, 1 Lava, 2 Purple

        public bool EnableNightSky { get; set; } = true;
        public double SkyOpacity { get; set; } = 72.0;
        public bool EnableNightMask { get; set; } = true;
        public bool EnableClouds { get; set; } = true;
        public bool EnableStars { get; set; } = true;

        public double CloudDensity { get; set; } = 78.0;
        public double ParallaxSpeed { get; set; } = 22.0;
        public double StarIntensity { get; set; } = 60.0;

        public bool EnableGammaControl { get; set; } = true;
        public double GammaBrightness { get; set; } = 88.0;
        public double BlueShift { get; set; } = 10.0;
        public double NightMaskStrength { get; set; } = 22.0;

        public int OverlayFps { get; set; } = 30;
        public int RenderScaleDiv { get; set; } = 3;
        public bool ForceBorderless { get; set; } = true;

        public bool DuckExternalAudio { get; set; } = false;
        public double ExternalVolume { get; set; } = 35.0;

        public double SkyMaxScreenRatio { get; set; } = 0.62;
    }
}
