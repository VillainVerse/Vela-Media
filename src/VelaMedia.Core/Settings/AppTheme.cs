namespace VelaMedia.Core.Settings;

public enum AppTheme
{
    Dark,
    Light,
    Midnight,
    Mocha,
    Moss,

    // Added with the appearance extras: resolve to Light or Dark from Windows, and a black-on-white maximum-contrast palette.
    System,
    HighContrast,
}
