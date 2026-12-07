using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Orbit.Actions.Tools;

/// <summary>
/// Deterministic, local-first Engineering, Electronics, Embedded, and QA utilities.
/// </summary>
public static class EngineeringToolkit
{
    public static double OhmsLawVoltage(double currentAmps, double resistanceOhms) => currentAmps * resistanceOhms;

    public static double OhmsLawCurrent(double voltageVolts, double resistanceOhms) =>
        resistanceOhms == 0 ? double.NaN : voltageVolts / resistanceOhms;

    public static double ElectricalPower(double voltageVolts, double currentAmps) => voltageVolts * currentAmps;

    public static double ParallelResistance(double r1, double r2) =>
        (r1 + r2) == 0 ? 0 : (r1 * r2) / (r1 + r2);

    public static double VoltageDivider(double vin, double r1, double r2) =>
        (r1 + r2) == 0 ? 0 : vin * (r2 / (r1 + r2));

    public static double RcTimeConstantSeconds(double resistanceOhms, double capacitanceFarads) =>
        resistanceOhms * capacitanceFarads;

    public static double FrequencyToPeriodSeconds(double hz) => hz == 0 ? double.NaN : 1.0 / hz;

    public static string FormatNumberBases(long value) =>
        $"DEC: {value} | HEX: 0x{value:X} | BIN: {Convert.ToString(value, 2)} | OCT: {Convert.ToString(value, 8)}";

    public static bool TryFormatNumberBases(string? raw, out string formatted)
    {
        formatted = "";
        var text = raw?.Trim();
        if (string.IsNullOrEmpty(text)) return false;

        long parsed;
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            if (!long.TryParse(text[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out parsed))
                return false;
        }
        else if (text.StartsWith("0b", StringComparison.OrdinalIgnoreCase))
        {
            try { parsed = Convert.ToInt64(text[2..], 2); }
            catch { return false; }
        }
        else if (!long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
        {
            return false;
        }

        formatted = FormatNumberBases(parsed);
        return true;
    }

    public static string ComputeSha256Hex(ReadOnlySpan<byte> bytes) =>
        Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    public static string ComputeSha256Hex(string text) =>
        ComputeSha256Hex(Encoding.UTF8.GetBytes(text));

    public static uint ComputeCrc32(ReadOnlySpan<byte> bytes)
    {
        uint crc = 0xFFFFFFFFu;
        foreach (byte b in bytes)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }
        return ~crc;
    }

    public static string NewUuidV4() => Guid.NewGuid().ToString("D");

    public static string CurrentUnixTimestamps()
    {
        var now = DateTimeOffset.UtcNow;
        return $"s: {now.ToUnixTimeSeconds()} | ms: {now.ToUnixTimeMilliseconds()}";
    }
}
