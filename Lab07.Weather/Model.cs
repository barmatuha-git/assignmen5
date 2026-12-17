internal enum TemperatureUnit
{
    Unknown = 0,
    Celsius,
    Fahrenheit,
    Kelvin
}

internal enum ParseError
{
    None = 0,
    EmptyLine,
    WrongFormat,
    InvalidDate,
    InvalidNumber,
    UnknownUnit,
    OutOfRange
}

internal enum Trend
{
    Steady = 0,
    Rising,
    Falling
}

internal readonly record struct Temperature
{
    public const double AbsoluteZero = -273.15;

    public Temperature(double celsius)
    {
        Celsius = celsius;
    }

    public double Celsius
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, AbsoluteZero);
            ArgumentOutOfRangeException.ThrowIfEqual(double.IsFinite(value), false, nameof(value));
            field = value;
        }
    }

    public double Fahrenheit => Celsius * 9 / 5 + 32;

    public double Kelvin => Celsius + 273.15;

    public static Temperature FromFahrenheit(double value) => new((value - 32) / 1.8);

    public static Temperature FromKelvin(double value) => new(value - 273.15);

    public Temperature WithDelta(double delta) => new(Celsius + delta);

    public void Deconstruct(out double celsius, out double kelvin)
    {
        (celsius, kelvin) = (Celsius, Kelvin);
    }
}

internal readonly record struct Reading(DateOnly Date, Temperature Value);

// Intentional mutable struct for demonstration 1 only.
internal struct MutablePoint
{
    public int X { get; set; }
}

// Record used only for the JSON demonstration.
internal sealed record Person(string Name, int Age);