using System;
using System.IO;
using System.Text.Json;
using System.Linq;
using System.Windows.Media;
namespace ChronosWidgets;
public static class DesktopDesign
{
    static readonly JsonDocument Data = Load();
    static JsonDocument Load() { using var stream=typeof(DesktopDesign).Assembly.GetManifestResourceStream("Chronos.DesktopDesign.json") ?? throw new InvalidOperationException("Missing design tokens");return JsonDocument.Parse(stream); }
    public static string Color(string name) => Data.RootElement.GetProperty(name).GetString()!;
    public static string Palette(string name, string role) => Data.RootElement.GetProperty("palettes").GetProperty(name).GetProperty(role).GetString()!;
    public static double Number(string name) => Data.RootElement.GetProperty(name).GetDouble();
    public static string Gradient(int index) => Data.RootElement.GetProperty("gradient")[index].GetString()!;
    public static FontFamily Font { get; } = new(string.Join(", ",Data.RootElement.GetProperty("font").EnumerateArray().Select(v=>v.GetString())));
}
