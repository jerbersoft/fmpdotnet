using System.Text.Json.Serialization;
using FmpDotNet.Serialization;
using NodaTime;

namespace FmpDotNet.Models;

/// <summary>One share split. Serves both <c>stable/splits</c>, which answers one symbol's whole history, and
/// <c>stable/splits-calendar</c>, which answers every symbol in a date range — five fields, measured identical
/// on 2026-08-28.
///
/// <para><b>The ratio is reported as the two numbers FMP sent, and nothing is computed from them.</b> A
/// forward split is <c>4/1</c>, a reverse split is <c>1/8</c>, and awkward real-world ratios are ordinary here:
/// <c>51/50</c> for a Taiwanese stock dividend and <c>5629/1000</c> for a Turkish spin-off, both in the same
/// captured response. Dividing them is the caller's business, at the precision the caller wants.</para></summary>
public sealed record StockSplit
{
    /// <summary>Ticker as FMP spells it. The calendar is global — <c>8011.T</c>, <c>SPICEISLIN.BO</c>,
    /// <c>MAZAYA.KW</c> and <c>GOODY.IS</c> all appear in one captured response — so a caller filtering to US
    /// listings must do so explicitly.</summary>
    [JsonPropertyName("symbol")] public string? Symbol { get; init; }

    /// <summary>The date the split takes effect, and the date the calendar path selects on.</summary>
    [JsonPropertyName("date")]
    [JsonConverter(typeof(NullableLocalDateJsonConverter))]
    public LocalDate? Date { get; init; }

    /// <summary>Shares held after the split, per <see cref="Denominator"/> shares held before.
    ///
    /// <para>A ratio can have fractional sides, so this takes <see langword="decimal"/>. All 961 calendar rows
    /// measured on 2026-08-28 were whole, with a largest numerator of <b>1,011,977</b>. That sample was once the
    /// argument for <see langword="int"/>. On 2026-12-22 <c>stable/splits-calendar</c> sent a numerator that
    /// <see langword="int"/> could not read, which cost the caller the whole response. The value was not
    /// recorded.</para></summary>
    [JsonPropertyName("numerator")] public decimal? Numerator { get; init; }

    /// <summary>Shares held before the split, per <see cref="Numerator"/> shares held after. Largest measured
    /// value 1,000,000 on 2026-08-28.
    ///
    /// <para>This takes <see langword="decimal"/> for the same reason as <see cref="Numerator"/>. No failing
    /// denominator has been observed. A reverse split such as 6.6-for-1 puts its fraction on this side.</para></summary>
    [JsonPropertyName("denominator")] public decimal? Denominator { get; init; }

    /// <summary>FMP's classification of the event, or <see langword="null"/> where it does not classify one.
    ///
    /// <para><b>Null on 16 of 961 rows measured 2026-08-28</b>, with every other field on those rows fully
    /// populated — so a null here is FMP declining to label the event, not a broken row. The three string values
    /// observed were <c>stock-split</c> ×934, <c>stock-dividend</c> ×10 and <c>spin-off</c> ×1.</para>
    ///
    /// <para>A string and not an enum: four values counting null, drawn from one response, is a sample rather
    /// than a domain, and an unlisted value should reach the caller unchanged rather than fail to
    /// deserialise.</para></summary>
    [JsonPropertyName("splitType")] public string? SplitType { get; init; }
}
