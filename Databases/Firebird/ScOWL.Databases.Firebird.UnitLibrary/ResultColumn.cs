using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace ScOWL.Databases.Firebird;

/// <summary>A column of an answer.</summary>
/// <param name="Type">The type of its values.</param>
/// <param name="LetterSet">For a text, the number of its character set.</param>
/// <param name="Scale">For an exact number, how many digits it has after the point, as a number below zero.</param>
/// <param name="Length">The most bytes of a value.</param>
internal readonly record struct ResultColumn(ValueType Type, int LetterSet, int Scale, int Length)
{
    private const int Octets = 1;
    private const int Utf8 = 4;

    // Firebird counts days from here, and the time of a day in steps of a tenth of a millisecond.
    private static readonly DateTime FirstDay = new(1858, 11, 17);
    private const int TicksInAStep = 1_000;

    /// <summary>Gets the type in Firebird's binary language, for a message that holds such values.</summary>
    internal byte[] Description => Type switch
    {
        ValueType.Fixed => [15, .. Short(LetterSet & 0xFF), .. Short(Length)],
        ValueType.Varying => [38, .. Short(LetterSet & 0xFF), .. Short(Length)],
        ValueType.Int16 => [7, (byte)Scale],
        ValueType.Int32 => [8, (byte)Scale],
        ValueType.Int64 => [16, (byte)Scale],
        ValueType.Int128 => [26, (byte)Scale],
        ValueType.Single => [10],
        ValueType.Double => [27],
        ValueType.Date => [12],
        ValueType.Time => [13],
        ValueType.Moment => [35],
        ValueType.MomentInUtc => [29],
        ValueType.Truth => [23],
        ValueType.Blob => [17, .. Short(LetterSet), .. Short(0)],
        ValueType.Nothing => [15, .. Short(0), .. Short(0)],
        _ => throw new NotSupportedException($"Firebird sent a type of value that ScOWL does not know: {(int)Type}."),
    };

    /// <summary>Describes a text that ScOWL sends.</summary>
    internal static ResultColumn ForText(int length) => new(ValueType.Varying, Utf8, 0, length);

    /// <summary>Writes a length or a number as Firebird's binary language does.</summary>
    internal static byte[] Short(int number)
    {
        byte[] bytes = new byte[sizeof(ushort)];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, (ushort)number);
        return bytes;
    }

    internal object? Read(WireStream stream) => Type switch
    {
        ValueType.Fixed => ReadText(stream.ReadFixed(Length)) is string text ? text.TrimEnd(' ') : throw stream.NotUnderstood(),
        ValueType.Varying when (LetterSet & 0xFF) == Octets => stream.ReadBytes(),
        ValueType.Varying => ReadText(stream.ReadBytes()),
        ValueType.Int16 or ValueType.Int32 => ReadExact(stream.ReadNumber()),
        ValueType.Int64 => ReadExact(stream.ReadLongNumber()),
        ValueType.Int128 => ReadExact(BinaryPrimitives.ReadInt128BigEndian(stream.ReadFixed(16))),
        ValueType.Single => double.Parse(BitConverter.Int32BitsToSingle(stream.ReadNumber()).ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture),
        ValueType.Double => BitConverter.Int64BitsToDouble(stream.ReadLongNumber()),
        ValueType.Date => DateOnly.FromDateTime(FirstDay.AddDays(stream.ReadNumber())),
        ValueType.Time => new TimeOnly((long)stream.ReadNumber() * TicksInAStep).ToString("HH:mm:ss.FFFF", CultureInfo.InvariantCulture),
        ValueType.Moment => ReadMoment(stream),
        ValueType.MomentInUtc => ReadMomentInUtc(stream),
        ValueType.Truth => stream.ReadFixed(1)[0] != 0,
        ValueType.Blob => stream.ReadFixed(sizeof(long)),
        _ => null,
    };

    private static DateTime ReadMoment(WireStream stream) => FirstDay.AddDays(stream.ReadNumber()).AddTicks((long)stream.ReadNumber() * TicksInAStep);

    private static DateTime ReadMomentInUtc(WireStream stream)
    {
        DateTime moment = ReadMoment(stream);
        _ = stream.ReadNumber();
        return DateTime.SpecifyKind(moment, DateTimeKind.Utc);
    }

    private static string ReadText(byte[] bytes) => Encoding.UTF8.GetString(bytes);

    // Whole numbers are longs, except for those that do not fit.
    private object ReadExact(Int128 digits)
    {
        if (Scale == 0 && digits >= long.MinValue && digits <= long.MaxValue)
        {
            return (long)digits;
        }

        const int MostDecimals = 28;
        if (-Scale > MostDecimals || digits < (Int128)decimal.MinValue || digits > (Int128)decimal.MaxValue)
        {
            return (double)digits * Math.Pow(10, Scale);
        }

        int[] parts = decimal.GetBits((decimal)digits);
        return new decimal(parts[0], parts[1], parts[2], digits < 0, (byte)-Scale);
    }
}
