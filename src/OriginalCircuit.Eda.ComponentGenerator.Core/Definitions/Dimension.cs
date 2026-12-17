using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OriginalCircuit.Eda.ComponentGenerator.Definitions;

/// <summary>
/// A package dimension in millimetres, as a datasheet gives it: any of minimum, nominal and
/// maximum, or a nominal with a symmetric tolerance. In JSON it is a number (an exact value) or
/// an object: <c>{"min": 0.3, "max": 0.5}</c>, <c>{"nom": 0.95}</c>,
/// <c>{"nom": 1.6, "tol": 0.1}</c>, <c>{"min": 1.5, "nom": 1.6, "max": 1.7}</c>, or a basic (boxed)
/// size <c>{"basic": 1.7}</c>.
/// </summary>
[JsonConverter(typeof(DimensionJsonConverter))]
public readonly record struct Dimension
{
    /// <summary>Creates a dimension from its limits and nominal.</summary>
    public Dimension(double? min, double? nom, double? max)
    {
        GivenMin = min;
        GivenNom = nom;
        GivenMax = max;
    }

    /// <summary>
    /// A basic (boxed, BSC) dimension: theoretically exact on the drawing, its tolerance carried by the
    /// drawing's general tolerances or by other dimensions. The IPC calculation takes it as exact,
    /// as it does any lone value, but nothing warns that it has no tolerance (request 20261217-0400 item 10).
    /// </summary>
    public bool Basic { get; init; }

    /// <summary>A basic dimension of <paramref name="value"/>.</summary>
    public static Dimension BasicValue(double value) => new(null, value, null) { Basic = true };

    /// <summary>The minimum as given, if any.</summary>
    public double? GivenMin { get; }

    /// <summary>The nominal as given, if any.</summary>
    public double? GivenNom { get; }

    /// <summary>The maximum as given, if any.</summary>
    public double? GivenMax { get; }

    /// <summary>An exact value (minimum, nominal and maximum all equal).</summary>
    public static Dimension Exact(double value) => new(null, value, null);

    /// <summary>An exact value.</summary>
    public static implicit operator Dimension(double value) => Exact(value);

    /// <summary>A range; the nominal is its middle.</summary>
    public static Dimension Range(double min, double max) => new(min, null, max);

    /// <summary>A nominal with a symmetric tolerance.</summary>
    public static Dimension Tolerance(double nominal, double tolerance) => new(nominal - tolerance, nominal, nominal + tolerance);

    /// <summary>Whether any value was given.</summary>
    public bool HasValue => GivenMin is not null || GivenNom is not null || GivenMax is not null;

    /// <summary>The minimum: as given, else the nominal, else the maximum.</summary>
    public double Min => GivenMin ?? GivenNom ?? GivenMax ?? 0;

    /// <summary>The maximum: as given, else the nominal, else the minimum.</summary>
    public double Max => GivenMax ?? GivenNom ?? GivenMin ?? 0;

    /// <summary>The nominal: as given, else the middle of the limits.</summary>
    public double Nominal => GivenNom ?? ((Min + Max) / 2);

    /// <summary>The tolerance range, maximum minus minimum.</summary>
    public double Spread => Max - Min;

    /// <summary>The dimension with every given value multiplied by <paramref name="factor"/> (a positive factor).</summary>
    public Dimension Scale(double factor) => new(GivenMin * factor, GivenNom * factor, GivenMax * factor) { Basic = Basic };

    /// <summary>The dimension with <paramref name="offset"/> added to every given value.</summary>
    public Dimension Shift(double offset) => new(GivenMin + offset, GivenNom + offset, GivenMax + offset) { Basic = Basic };

    /// <inheritdoc/>
    public override string ToString()
    {
        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        return GivenMin is null && GivenMax is null ? F(Nominal) : $"{F(Min)}/{F(Nominal)}/{F(Max)}";
    }
}

/// <summary>Reads and writes <see cref="Dimension"/> as a number or a min/nom/max/tol object.</summary>
public sealed class DimensionJsonConverter : JsonConverter<Dimension>
{
    /// <inheritdoc/>
    public override Dimension Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number)
        {
            return Dimension.Exact(reader.GetDouble());
        }

        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("A dimension must be a number (mm) or an object with min, nom, max, tol or basic.");
        }

        double? min = null, nom = null, max = null, tol = null, basic = null;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("A dimension object holds only min, nom, max, tol and basic.");
            }

            string name = reader.GetString()!;
            reader.Read();
            if (reader.TokenType != JsonTokenType.Number)
            {
                throw new JsonException($"Dimension field '{name}' must be a number (mm).");
            }

            double v = reader.GetDouble();
            switch (name)
            {
                case "min": min = v; break;
                case "nom": nom = v; break;
                case "max": max = v; break;
                case "tol": tol = v; break;
                case "basic": basic = v; break;
                default: throw new JsonException($"Unknown dimension field '{name}': use min, nom, max, tol or basic.");
            }
        }

        if (basic is double exact)
        {
            if (min is not null || nom is not null || max is not null || tol is not null)
            {
                throw new JsonException("A basic dimension is the one value: give 'basic' alone.");
            }

            return Dimension.BasicValue(exact);
        }

        if (tol is double t)
        {
            if (nom is not double n || min is not null || max is not null)
            {
                throw new JsonException("A dimension with 'tol' needs 'nom' and no 'min' or 'max'.");
            }

            return Dimension.Tolerance(n, Math.Abs(t));
        }

        if (min is null && nom is null && max is null)
        {
            throw new JsonException("A dimension object needs at least one of min, nom or max.");
        }

        return new Dimension(min, nom, max);
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, Dimension value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        if (value.Basic && value.GivenNom is double boxed)
        {
            writer.WriteStartObject();
            writer.WriteNumber("basic", boxed);
            writer.WriteEndObject();
            return;
        }

        if (value.GivenMin is null && value.GivenMax is null && value.GivenNom is double exact)
        {
            writer.WriteNumberValue(exact);
            return;
        }

        writer.WriteStartObject();
        if (value.GivenMin is double a)
        {
            writer.WriteNumber("min", a);
        }

        if (value.GivenNom is double n)
        {
            writer.WriteNumber("nom", n);
        }

        if (value.GivenMax is double b)
        {
            writer.WriteNumber("max", b);
        }

        writer.WriteEndObject();
    }
}
