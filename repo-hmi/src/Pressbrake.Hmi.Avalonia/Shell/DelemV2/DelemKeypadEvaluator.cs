using System.Data;
using System.Globalization;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// Pure scientific/arithmetic evaluator for the Delem DA-69S Desktop Calculator &amp; Numeric Keypad
/// (<c>SH-F04</c>) and canonical <c>.STEP</c> file list (<c>UP-01</c>).
/// </summary>
public static class DelemKeypadEvaluator
{
    public static readonly string[] StepSampleFiles =
    [
        "05_Bracket_2mm.STEP",
        "06_Container_Box.STEP",
        "08_MotorCover.STEP",
        "99_Solid_Cube_50mm.STEP",
    ];

    public static void ApplyToken(DelemShellViewModel vm, string token)
    {
        string buf = vm.KeypadBuffer;
        double mem = vm.KeypadMemory;

        switch (token)
        {
            case "C":
                buf = "0";
                break;
            case "BS":
                buf = buf.Length <= 1 ? "0" : buf[..^1];
                break;
            case "±":
                buf = buf.StartsWith("-", StringComparison.Ordinal) ? buf[1..] : (buf == "0" ? "0" : "-" + buf);
                break;
            case "Mc":
                mem = 0.0;
                break;
            case "Mr":
                buf = mem.ToString("0.###", CultureInfo.InvariantCulture);
                break;
            case "M+":
                if (TryEvaluate(buf, out double addV)) mem += addV;
                break;
            case "M-":
                if (TryEvaluate(buf, out double subV)) mem -= subV;
                break;
            case "√":
                if (TryEvaluate(buf, out double sq) && sq >= 0.0)
                    buf = Math.Round(Math.Sqrt(sq), 4).ToString(CultureInfo.InvariantCulture);
                break;
            case "x²":
                if (TryEvaluate(buf, out double v2))
                    buf = Math.Round(v2 * v2, 4).ToString(CultureInfo.InvariantCulture);
                break;
            case "%":
                if (TryEvaluate(buf, out double pct))
                    buf = Math.Round(pct * 0.01, 4).ToString(CultureInfo.InvariantCulture);
                break;
            default:
                string mapped = token switch { "÷" => "/", "×" => "*", "−" => "-", _ => token };
                buf = buf == "0" && char.IsDigit(mapped[0]) ? mapped : buf + mapped;
                break;
        }
        vm.SetKeypadState(buf, mem);
    }

    public static bool TryEvaluate(string expr, out double result)
    {
        result = 0.0;
        if (string.IsNullOrWhiteSpace(expr)) return false;
        string clean = expr.Trim().Replace("÷", "/").Replace("×", "*").Replace("−", "-");
        if (double.TryParse(clean, NumberStyles.Float, CultureInfo.InvariantCulture, out double direct) && double.IsFinite(direct))
        {
            result = direct;
            return true;
        }
        try
        {
            using var dt = new DataTable { Locale = CultureInfo.InvariantCulture };
            object? raw = dt.Compute(clean, null);
            double v = Convert.ToDouble(raw, CultureInfo.InvariantCulture);
            if (!double.IsFinite(v)) return false;
            result = v;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static void RunStepImportPreview(DelemShellViewModel vm) => vm.ConvertSelectedStepFile();
}
