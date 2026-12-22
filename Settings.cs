namespace ROBRUNRedux
{
    public class AppSettings
    {
        public static AppSettings Current { get; set; } = new AppSettings();

        public int SkyPreset { get; set; } = 0;
        public bool EnableNightSky { get; set; } = true;
        public double SkyOpacity { get; set; } = 74.0;
        public bool EnableNightMask { get; set; } = true;
        public bool EnableClouds { get; set; } = true;
        public bool EnableStars { get; set; } = true;
        public double CloudDensity { get; set; } = 80.0;
        public double ParallaxSpeed { get; set; } = 22.0;
        public double StarIntensity { get; set; } = 60.0;

        public bool EnableGammaControl { get; set; } = true;
        public double GammaBrightness { get; set; } = 88.0;
        public double BlueShift { get; set; } = 10.0;
        public double NightMaskStrength { get; set; } = 22.0;

        public int OverlayFps { get; set; } = 60;
        public int RenderScaleDiv { get; set; } = 1;
        public bool ForceBorderless { get; set; } = true;

        public bool DuckExternalAudio { get; set; } = false;
        public double ExternalVolume { get; set; } = 35.0;

        public double SkyMaxScreenRatio { get; set; } = 0.62;

        public bool EnableTracers { get; set; } = true;
        public string TracerColorHex { get; set; } = "#2F80ED";
        public double TracerThickness { get; set; } = 3.0;
        public double TracerTrailMs { get; set; } = 200.0;
        public double TracerFireIntervalMs { get; set; } = 110.0;
        public bool TracerRequireAudio { get; set; } = true;
        public double TracerAudioThreshold { get; set; } = 0.10;

        public bool EnableWardrobe { get; set; } = true;
        public string EquippedItemId { get; set; } = "";
        public double AnchorX { get; set; } = 0.30;
        public double AnchorY { get; set; } = 0.62;
        public double WardrobeOffsetX { get; set; } = 0.0;
        public double WardrobeOffsetY { get; set; } = 0.0;
        public double WardrobeScale { get; set; } = 1.0;
        public double MouseParallaxFactor { get; set; } = 0.35;

        public bool EnableCrosshair { get; set; } = true;
        public int CrosshairStyle { get; set; } = 0;
        public string CrosshairColorHex { get; set; } = "#00FF66";
        public double CrosshairSize { get; set; } = 10.0;
        public double CrosshairThickness { get; set; } = 2.0;
        public double CrosshairGap { get; set; } = 5.0;
        public double CrosshairDotSize { get; set; } = 3.0;
        public bool CrosshairOutline { get; set; } = true;
        public double CrosshairOutlineThickness { get; set; } = 1.0;
        public double CrosshairOpacity { get; set; } = 90.0;
        public double CrosshairOffsetX { get; set; } = 0.0;
        public double CrosshairOffsetY { get; set; } = 0.0;
        public bool CrosshairHideWhenCursor { get; set; } = true;

        public string RobRunExePath { get; set; } = "";
    }
}
