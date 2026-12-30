using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace ScOWL.Databases.MySql;

/// <summary>Turns MySQL's bytes for a value into the .NET value that ScOWL uses.</summary>
internal static class ColumnValues
{
    // The numbers that the protocol gives to MySQL's types.
    private const byte Tiny = 1;
    private const byte Short = 2;
    private const byte Long = 3;
    private const byte Float = 4;
    private const byte Double = 5;
    private const byte Null = 6;
    private const byte Timestamp = 7;
    private const byte LongLong = 8;
    private const byte Int24 = 9;
    private const byte Date = 10;
    private const byte Time = 11;
    private const byte DateAndTime = 12;
    private const byte Year = 13;
    private const byte Bit = 16;
    private const byte Json = 245;
    private const byte OldDecimal = 0;
    private const byte NewDecimal = 246;

    /// <summary>Reads a value. Whatever .NET cannot hold, such as the date 0000-00-00, becomes a text.</summary>
    internal static object? Read(ResultColumn column, PacketReader reader) => column.Type switch
    {
        Null => null,

        // MySQL has no type for true and false. BOOLEAN is its other name for TINYINT(1).
        Tiny when column is { Length: 1, IsUnsigned: false } => reader.ReadByte() != 0,
        Tiny => column.IsUnsigned ? (long)reader.ReadByte() : (sbyte)reader.ReadByte(),
        Short or Year => column.IsUnsigned ? (long)reader.ReadShortNumber() : (short)reader.ReadShortNumber(),
        Long or Int24 => column.IsUnsigned ? (long)reader.ReadNumber() : (int)reader.ReadNumber(),
        LongLong => ReadLong(reader.ReadLongNumber(), column.IsUnsigned),

        // The shortest text of a float is what was stored. As a double, 0.1 would become 0.10000000149011612.
        Float => double.Parse(reader.ReadFloat().ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture),
        Double => reader.ReadDouble(),
        OldDecimal or NewDecimal => ReadDecimal(Encoding.UTF8.GetString(reader.ReadLengthAndBytes())),
        Date => ReadMoment(reader.ReadLengthAndBytes(), isDate: true, DateTimeKind.Unspecified),
        DateAndTime => ReadMoment(reader.ReadLengthAndBytes(), isDate: false, DateTimeKind.Unspecified),

        // ScOWL asked for UTC.
        Timestamp => ReadMoment(reader.ReadLengthAndBytes(), isDate: false, DateTimeKind.Utc),
        Time => ReadTime(reader.ReadLengthAndBytes()),
        Bit => ReadBits(reader.ReadLengthAndBytes(), column.Length),
        // JSON is text, but MySQL says that it is bytes.
        Json => Encoding.UTF8.GetString(reader.ReadLengthAndBytes()),
        _ when column.IsBinary => reader.ReadLengthAndBytes().ToArray(),
        _ => Encoding.UTF8.GetString(reader.ReadLengthAndBytes()),
    };

    private static object ReadLong(long number, bool isUnsigned) => isUnsigned && number < 0 ? (object)(decimal)(ulong)number : number;

    private static object ReadDecimal(string text) =>
        decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal exact) ? exact : double.Parse(text, CultureInfo.InvariantCulture);

    private static object ReadBits(ReadOnlySpan<byte> bytes, uint length)
    {
        ulong number = 0;
        foreach (byte part in bytes)
        {
            number = (number << 8) | part;
        }

        return length == 1 ? number != 0 : ReadLong((long)number, isUnsigned: true);
    }

    // The server leaves out the time when it is midnight, the fraction when there is none, and everything for 0000-00-00.
    private static object ReadMoment(ReadOnlySpan<byte> bytes, bool isDate, DateTimeKind kind)
    {
        const int DateLength = 4;
        const int SecondsLength = 7;
        Span<byte> all = stackalloc byte[11];
        all.Clear();
        bytes.CopyTo(all);
        int year = BinaryPrimitives.ReadUInt16LittleEndian(all);
        int micros = (int)BinaryPrimitives.ReadUInt32LittleEndian(all[SecondsLength..]);
        (int month, int day, int hour, int minute, int second) = (all[2], all[3], all[DateLength], all[5], all[6]);

        // MySQL can hold the 0th of a month, and .NET cannot.
        if (year == 0 || month == 0 || day == 0)
        {
            string date = string.Create(CultureInfo.InvariantCulture, $"{year:0000}-{month:00}-{day:00}");
            return isDate ? date : string.Create(CultureInfo.InvariantCulture, $"{date} {hour:00}:{minute:00}:{second:00}");
        }

        return isDate
            ? new DateOnly(year, month, day)
            : new DateTime(year, month, day, hour, minute, second, kind).AddMicroseconds(micros);
    }

    private static string ReadTime(ReadOnlySpan<byte> bytes)
    {
        const int HoursInADay = 24;
        Span<byte> all = stackalloc byte[12];
        all.Clear();
        bytes.CopyTo(all);
        long hours = (BinaryPrimitives.ReadUInt32LittleEndian(all[1..]) * (long)HoursInADay) + all[5];
        uint micros = BinaryPrimitives.ReadUInt32LittleEndian(all[8..]);
        string fraction = micros == 0 ? string.Empty : string.Create(CultureInfo.InvariantCulture, $".{micros:000000}").TrimEnd('0');
        return string.Create(CultureInfo.InvariantCulture, $"{(all[0] == 1 ? "-" : string.Empty)}{hours:00}:{all[6]:00}:{all[7]:00}{fraction}");
    }
}
