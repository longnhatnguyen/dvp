namespace DvpDashboard.Api.Data.Mock;

/// <summary>
/// Bộ sinh ngẫu nhiên có seed cố định. Chế độ <c>deterministic</c> trả về giá trị kỳ vọng
/// (không nhiễu) — dùng chính mô hình sinh dữ liệu để tạo số kế hoạch nhất quán với thực hiện.
/// </summary>
internal sealed class Sampler(int seed, bool deterministic)
{
    private const double GoldenRatioFraction = 0.6180339887498949;
    private readonly Random _rng = new(seed);
    private int _sequence;

    public bool Deterministic => deterministic;

    public double Normal(double mean, double sd)
    {
        if (deterministic) return mean;
        var u1 = 1.0 - _rng.NextDouble();
        var u2 = _rng.NextDouble();
        return mean + sd * Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
    }

    public double Exponential(double mean) =>
        deterministic ? mean : -mean * Math.Log(1.0 - _rng.NextDouble());

    /// <summary>Chọn chỉ số theo trọng số. Deterministic: dãy low-discrepancy, vẫn đúng tỷ trọng.</summary>
    public int Pick(IReadOnlyList<double> weights)
    {
        var u = deterministic
            ? (++_sequence * GoldenRatioFraction) % 1.0
            : _rng.NextDouble();
        var total = weights.Sum();
        var acc = 0.0;
        for (var i = 0; i < weights.Count; i++)
        {
            acc += weights[i] / total;
            if (u < acc) return i;
        }
        return weights.Count - 1;
    }
}
