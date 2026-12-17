using System.Globalization;
using System.Text.Json;

// Task 4: the sample data and report.
string[] lines =
[
    "2026-12-05;300;K",
    "2026-12-03;21.5;C",
    "2026-12-04;77;f",
    "",
    "incorrect",
    "2026-99-03;20;C",
    "2026-12-03;hello;C",
    "2026-12-03;20;X",
    "2026-12-03;-500;C"
];
ParseError[] expected =
[
    ParseError.None, ParseError.None, ParseError.None,
    ParseError.EmptyLine, ParseError.WrongFormat, ParseError.InvalidDate,
    ParseError.InvalidNumber, ParseError.UnknownUnit, ParseError.OutOfRange
];
Reading[] accepted = new Reading[lines.Length];
(int Valid, int Invalid) counts = (0, 0);
bool allPassed = true;

Console.WriteLine("=== Parsing results ===");
for (int i = 0; i < lines.Length; i++)
{
    bool success = TryParseReading(lines[i], out Reading reading, out ParseError error);
    allPassed &= error == expected[i] && success == (expected[i] == ParseError.None);
    if (success)
    {
        accepted[counts.Valid] = reading;
        counts.Valid++;
    }
    else
    {
        counts.Invalid++;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Line {i + 1}: {error}"));
    }
}
Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Valid: {counts.Valid}; Invalid: {counts.Invalid}"));
allPassed &= counts == (3, 6);

Span<Reading> readings = accepted.AsSpan(0, counts.Valid);
if (!readings.IsEmpty)
{
    var (min, max, avg) = Analyze(readings);
    SortInPlace(readings);
    Console.WriteLine("\n=== Weather report ===");
    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Minimum: {min.Celsius:F2} C"));
    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Maximum: {max.Celsius:F2} C"));
    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Average: {avg:F2} C"));
    Console.WriteLine("Trends:");
    for (int i = 1; i < readings.Length; i++)
    {
        Reading previous = readings[i - 1];
        Reading current = readings[i];
        Trend trend = Classify(previous.Value.Celsius, current.Value.Celsius);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{previous.Date:yyyy-MM-dd} -> {current.Date:yyyy-MM-dd}: {trend}"));
    }
    Console.WriteLine("Sorted readings:");
    foreach (Reading reading in readings)
    {
        if (reading.Value is (var celsius, >= 0))
        {
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{reading.Date:yyyy-MM-dd}: {celsius:F2} C"));
        }
    }
    allPassed &= Near(min.Celsius, 21.5) && Near(max.Celsius, 26.85) && Near(avg, 24.45);
    allPassed &= readings.Length == 3 && readings[0].Date == new DateOnly(2026, 12, 3)
        && readings[1].Date == new DateOnly(2026, 12, 4) && readings[2].Date == new DateOnly(2026, 12, 5);
}
else
{
    allPassed = false;
}
allPassed &= Near(Temperature.FromFahrenheit(77).Celsius, 25)
    && Near(Temperature.FromKelvin(300).Celsius, 26.85)
    && Near(new Temperature(25).Fahrenheit, 77)
    && Near(new Temperature(25).Kelvin, 298.15)
    && Near(new Temperature(25).WithDelta(2).Celsius, 27)
    && Classify(1, 2) == Trend.Rising && Classify(2, 1) == Trend.Falling
    && Classify(2, 2) == Trend.Steady;
allPassed &= DemonstrateMutableStruct();
allPassed &= DemonstrateJson();
allPassed &= DemonstrateAllocations();
Console.WriteLine(allPassed ? "\nAll checks passed." : "\nChecks failed.");
return allPassed ? 0 : 1;

// Task 2: parsing without allocating substrings.
static bool TryParseReading(ReadOnlySpan<char> line, out Reading reading, out ParseError error)
{
    reading = default;
    error = ParseError.None;
    if (line.IsEmpty)
    {
        error = ParseError.EmptyLine;
        return false;
    }
    int first = line.IndexOf(';');
    if (first < 0)
    {
        error = ParseError.WrongFormat;
        return false;
    }
    ReadOnlySpan<char> rest = line[(first + 1)..];
    int second = rest.IndexOf(';');
    if (second < 0)
    {
        error = ParseError.WrongFormat;
        return false;
    }
    ReadOnlySpan<char> unit = rest[(second + 1)..];
    if (unit.IndexOf(';') >= 0)
    {
        error = ParseError.WrongFormat;
        return false;
    }
    return TryParseParts(line[..first], rest[..second], unit, out reading, out error);
}

static bool TryParseParts(ReadOnlySpan<char> datePart, ReadOnlySpan<char> numberPart,
    ReadOnlySpan<char> unitPart, out Reading reading, out ParseError error)
{
    reading = default;
    error = ParseError.None;
    if (!DateOnly.TryParse(datePart, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date))
    {
        error = ParseError.InvalidDate;
        return false;
    }
    if (!double.TryParse(numberPart, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
    {
        error = ParseError.InvalidNumber;
        return false;
    }
    TemperatureUnit unit = unitPart.Length == 1 ? unitPart[0] switch
    {
        'C' or 'c' => TemperatureUnit.Celsius,
        'F' or 'f' => TemperatureUnit.Fahrenheit,
        'K' or 'k' => TemperatureUnit.Kelvin,
        _ => TemperatureUnit.Unknown
    } : TemperatureUnit.Unknown;
    if (unit == TemperatureUnit.Unknown)
    {
        error = ParseError.UnknownUnit;
        return false;
    }
    double celsius = unit switch
    {
        TemperatureUnit.Fahrenheit => (number - 32) / 1.8,
        TemperatureUnit.Kelvin => number - 273.15,
        _ => number
    };
    if (!double.IsFinite(celsius) || celsius < Temperature.AbsoluteZero)
    {
        error = ParseError.OutOfRange;
        return false;
    }
    Temperature temperature = unit switch
    {
        TemperatureUnit.Fahrenheit => Temperature.FromFahrenheit(number),
        TemperatureUnit.Kelvin => Temperature.FromKelvin(number),
        _ => new Temperature(number)
    };
    reading = new Reading(date, temperature);
    return true;
}

// Task 3: analysis, classification and insertion sort.
static (Temperature Min, Temperature Max, double Average) Analyze(ReadOnlySpan<Reading> readings)
{
    ArgumentOutOfRangeException.ThrowIfZero(readings.Length);
    Temperature min = readings[0].Value;
    Temperature max = readings[0].Value;
    double sum = 0;
    foreach (Reading reading in readings)
    {
        Temperature value = reading.Value;
        if (value.Celsius < min.Celsius)
        {
            min = value;
        }
        if (value.Celsius > max.Celsius)
        {
            max = value;
        }
        sum += value.Celsius;
    }
    return (min, max, sum / readings.Length);
}

static Trend Classify(double previous, double current) => (previous, current) switch
{
    (var a, var b) when b > a => Trend.Rising,
    (var a, var b) when b < a => Trend.Falling,
    _ => Trend.Steady
};

static void SortInPlace(Span<Reading> readings)
{
    for (int i = 1; i < readings.Length; i++)
    {
        int j = i;
        while (j > 0 && readings[j].Date < readings[j - 1].Date)
        {
            (readings[j], readings[j - 1]) = (readings[j - 1], readings[j]);
            j--;
        }
    }
}

static bool Near(double a, double b) => Math.Abs(a - b) < 0.000001;

static bool DemonstrateMutableStruct()
{
    Console.WriteLine("\n=== Mutable struct ===");
    List<MutablePoint> list = [new MutablePoint { X = 1 }];
    // list[0].X = 5; // CS1612: the indexer returns a copy.
    MutablePoint copy = list[0];
    copy.X = 5;
    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"List: {list[0].X}; Copy: {copy.X}"));
    return list[0].X == 1 && copy.X == 5;
}

static bool DemonstrateJson()
{
    Console.WriteLine("\n=== JSON and tuples ===");
    var tuple = (Name: "Ann", Age: 30);
    var anonymous = new { Name = "Ann", Age = 30 };
    Person person = new("Ann", 30);
    string tupleJson = JsonSerializer.Serialize(tuple);
    string anonymousJson = JsonSerializer.Serialize(anonymous);
    string recordJson = JsonSerializer.Serialize(person);
    Console.WriteLine($"Tuple: {tupleJson}");
    Console.WriteLine($"Anonymous: {anonymousJson}");
    Console.WriteLine($"Record: {recordJson}");
    return tupleJson == "{}" && anonymousJson == "{\"Name\":\"Ann\",\"Age\":30}" && recordJson == anonymousJson;
}

static bool TryParseWithSplit(string line, out Reading reading, out ParseError error)
{
    reading = default;
    if (line.Length == 0)
    {
        error = ParseError.EmptyLine;
        return false;
    }
    string[] parts = line.Split(';');
    if (parts.Length != 3)
    {
        error = ParseError.WrongFormat;
        return false;
    }
    return TryParseParts(parts[0], parts[1], parts[2], out reading, out error);
}

static bool DemonstrateAllocations()
{
    Console.WriteLine("\n=== Allocations ===");
    const string sample = "2026-12-03;21.5;C";
    const int iterations = 100_000;
    for (int i = 0; i < 1000; i++)
    {
        _ = TryParseWithSplit(sample, out _, out _);
        _ = TryParseReading(sample, out _, out _);
    }
    int splitValid = 0;
    long before = GC.GetAllocatedBytesForCurrentThread();
    for (int i = 0; i < iterations; i++)
    {
        if (TryParseWithSplit(sample, out _, out _))
        {
            splitValid++;
        }
    }
    long splitBytes = GC.GetAllocatedBytesForCurrentThread() - before;
    int spanValid = 0;
    before = GC.GetAllocatedBytesForCurrentThread();
    for (int i = 0; i < iterations; i++)
    {
        if (TryParseReading(sample, out _, out _))
        {
            spanValid++;
        }
    }
    long spanBytes = GC.GetAllocatedBytesForCurrentThread() - before;
    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Split: {splitBytes} bytes"));
    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Span: {spanBytes} bytes"));
    return splitValid == iterations && spanValid == iterations && spanBytes < splitBytes;
}