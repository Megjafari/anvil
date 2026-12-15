namespace Anvil.Api.Settings;

// A setting changed in the app, stored as JSON under its key, so a new one needs no new table.
public sealed class AppSetting
{
    public const int KeyMaxLength = 100;

    public required string Key { get; init; }

    public required string Value { get; set; }
}
