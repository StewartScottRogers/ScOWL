using System.Globalization;
using System.Text;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.DuckDb;

/// <summary>Turns DuckDB's values of one column into the .NET values that ScOWL uses.</summary>
/// <param name="kind">The type of the values.</param>
/// <param name="storedAs">For an exact number, the whole number that it is kept as.</param>
/// <param name="scale">For an exact number, how many digits it has after the point.</param>
internal sealed class ColumnReader(ValueKind kind, ValueKind storedAs, byte scale)
{
    /// <summary>Reads a value.</summary>
    /// <param name="data">Where the values of the column start.</param>
    /// <param name="row">Which value to read, from 0.</param>
    internal unsafe object Read(nint data, int row) => kind switch
    {
        ValueKind.Truth => ((byte*)data)[row] != 0,
        ValueKind.Single => double.Parse(((float*)data)[row].ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture),
        ValueKind.Double => ((double*)data)[row],
        ValueKind.Exact => ReadExact(ReadWhole(data, row, storedAs)),
        ValueKind.Date => ReadDate(((int*)data)[row]),
        ValueKind.Moment => ReadMoment(((long*)data)[row], DateTimeKind.Unspecified),
        ValueKind.MomentInUtc => ReadMoment(((long*)data)[row], DateTimeKind.Utc),
        ValueKind.Text => Encoding.UTF8.GetString(ReadBytes(data, row)),
        ValueKind.Bytes => ReadBytes(data, row).ToArray(),
        _ => Shorten(ReadWhole(data, row, kind)),
    };

    private static unsafe Int128 ReadWhole(nint data, int row, ValueKind kind) => kind switch
    {
        ValueKind.Int8 => ((sbyte*)data)[row],
        ValueKind.Int16 => ((short*)data)[row],
        ValueKind.Int32 => ((int*)data)[row],
        ValueKind.Int64 => ((long*)data)[row],
        ValueKind.UInt8 => ((byte*)data)[row],
        ValueKind.UInt16 => ((ushort*)data)[row],
        ValueKind.UInt32 => ((uint*)data)[row],
        ValueKind.UInt64 => ((ulong*)data)[row],
        ValueKind.Int128 => new Int128((ulong)((long*)data)[(2 * row) + 1], ((ulong*)data)[2 * row]),
        _ => throw new DatabaseException("DuckDB sent a type of value that ScOWL does not know."),
    };

    // Whole numbers are longs, except for those that do not fit.
    private static object Shorten(Int128 number)
    {
        if (number >= long.MinValue && number <= long.MaxValue)
        {
            return (long)number;
        }

        return number >= (Int128)decimal.MinValue && number <= (Int128)decimal.MaxValue ? (decimal)number : (double)number;
    }

    private object ReadExact(Int128 digits)
    {
        const int MostDecimals = 28;
        bool fits = scale <= MostDecimals && digits >= (Int128)decimal.MinValue && digits <= (Int128)decimal.MaxValue;
        if (!fits)
        {
            return (double)digits / Math.Pow(10, scale);
        }

        int[] parts = decimal.GetBits((decimal)digits);
        return new decimal(parts[0], parts[1], parts[2], digits < 0, scale);
    }

    private static object ReadDate(int days)
    {
        int day = DateOnly.FromDateTime(DateTime.UnixEpoch).DayNumber;
        return days >= -day && days <= DateOnly.MaxValue.DayNumber - day ? DateOnly.FromDayNumber(day + days) : ReadEndless(days > 0);
    }

    private static object ReadMoment(long microseconds, DateTimeKind kind)
    {
        long first = (DateTime.MinValue - DateTime.UnixEpoch).Ticks / TimeSpan.TicksPerMicrosecond;
        long last = (DateTime.MaxValue - DateTime.UnixEpoch).Ticks / TimeSpan.TicksPerMicrosecond;
        return microseconds >= first && microseconds <= last
            ? DateTime.SpecifyKind(DateTime.UnixEpoch.AddTicks(microseconds * TimeSpan.TicksPerMicrosecond), kind)
            : ReadEndless(microseconds > 0);
    }

    // DuckDB has a date after and one before all others. It also has the years before 1 and after 9999, which .NET lacks.
    private static string ReadEndless(bool isLast) => isLast ? "infinity" : "-infinity";

    // A short text is inside its record. For a long one, the record says where it is.
    private static unsafe ReadOnlySpan<byte> ReadBytes(nint data, int row)
    {
        const int RecordLength = 16;
        const int LongestInside = 12;
        byte* record = (byte*)data + ((long)row * RecordLength);
        int length = *(int*)record;
        return new ReadOnlySpan<byte>(length <= LongestInside ? record + sizeof(int) : *(byte**)(record + sizeof(long)), length);
    }
}
