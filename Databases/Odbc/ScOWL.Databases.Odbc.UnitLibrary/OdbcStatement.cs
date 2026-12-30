using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace ScOWL.Databases.Odbc;

/// <summary>One statement: sends its values, runs it and reads its rows.</summary>
internal sealed class OdbcStatement : IDisposable
{
    private const int BufferBytes = 8192;
    private const nint IsNull = -1;
    private const nint TotalUnknown = -4;

    private const short CharactersAsUtf16 = -8;
    private const short SignedBigInteger = -25;
    private const short DoubleNumber = 8;
    private const short Bit = -7;
    private const short Binary = -2;

    private readonly nint _statement;
    private readonly nint _buffer = Marshal.AllocHGlobal(BufferBytes);
    private short[] _columnTypes = [];

    private OdbcStatement(nint statement) => _statement = statement;

    internal static OdbcStatement Create(nint connection)
    {
        short result = NativeOdbc.SQLAllocHandle(NativeOdbc.StatementHandle, connection, out nint statement);
        OdbcConnection.ThrowIfFailed(result, NativeOdbc.ConnectionHandle, connection);
        return new OdbcStatement(statement);
    }

    internal void Execute(string sql, IReadOnlyList<object> parameters, bool hasLongRealNumbers)
    {
        List<nint> memory = [];
        try
        {
            for (int index = 0; index < parameters.Count; index++)
            {
                Bind((ushort)(index + 1), parameters[index], memory);
            }

            Check(NativeOdbc.SQLExecDirectW(_statement, sql, sql.Length));
        }
        finally
        {
            memory.ForEach(Marshal.FreeHGlobal);
        }

        Check(NativeOdbc.SQLNumResultCols(_statement, out short count));
        _columnTypes = Enumerable.Range(1, count).Select(number => ReadColumnType((ushort)number, hasLongRealNumbers)).ToArray();
    }

    /// <summary>Reads the next row, or returns null after the last one.</summary>
    internal object?[]? ReadRow()
    {
        short result = NativeOdbc.SQLFetch(_statement);
        if (result == NativeOdbc.NoData)
        {
            return null;
        }

        Check(result);
        object?[] row = new object?[_columnTypes.Length];
        for (int index = 0; index < row.Length; index++)
        {
            row[index] = ReadValue((ushort)(index + 1), _columnTypes[index]);
        }

        return row;
    }

    public void Dispose()
    {
        _ = NativeOdbc.SQLFreeHandle(NativeOdbc.StatementHandle, _statement);
        Marshal.FreeHGlobal(_buffer);
    }

    private void Check(short result) => OdbcConnection.ThrowIfFailed(result, NativeOdbc.StatementHandle, _statement);

    private short ReadColumnType(ushort number, bool hasLongRealNumbers)
    {
        Check(NativeOdbc.SQLDescribeColW(_statement, number, nint.Zero, 0, nint.Zero, out short dataType, out nuint size, out _, out _));
        const int DigitsOfADouble = 17;
        return hasLongRealNumbers && OdbcTypes.IsRealNumber(dataType) && size > DigitsOfADouble ? OdbcTypes.Decimal : dataType;
    }

    private void Bind(ushort number, object value, List<nint> memory)
    {
        switch (value)
        {
            case long whole:
                Bind(number, SignedBigInteger, OdbcTypes.BigInteger, 0, 0, BitConverter.GetBytes(whole), memory);
                break;
            case double real:
                Bind(number, DoubleNumber, OdbcTypes.Double, 0, 0, BitConverter.GetBytes(real), memory);
                break;
            case bool truth:
                Bind(number, Bit, OdbcTypes.Bit, 0, 0, [truth ? (byte)1 : (byte)0], memory);
                break;
            case decimal exact:
                byte[] digits = Encoding.Unicode.GetBytes(exact.ToString(CultureInfo.InvariantCulture));
                Bind(number, CharactersAsUtf16, OdbcTypes.Decimal, CountDigits(exact), exact.Scale, digits, memory);
                break;
            case string text:
                short textType = text.Length > OdbcTypes.LongestShortText ? OdbcTypes.LongUnicodeText : OdbcTypes.UnicodeText;
                Bind(number, CharactersAsUtf16, textType, (nuint)Math.Max(1, text.Length), 0, Encoding.Unicode.GetBytes(text), memory);
                break;
            default:
                throw new NotSupportedException($"A value of type {value.GetType().Name} cannot be sent to a database.");
        }
    }

    // SQL Server makes room for as many digits as a value claims to have. When all 38 are taken, it cuts fractions off products.
    private static nuint CountDigits(decimal exact)
    {
        int digits = exact.ToString(CultureInfo.InvariantCulture).Count(char.IsAsciiDigit);
        return (nuint)digits;
    }

    private void Bind(ushort number, short valueType, short parameterType, nuint size, short decimalDigits, byte[] bytes, List<nint> memory)
    {
        const short InputParameter = 1;
        nint value = Marshal.AllocHGlobal(Math.Max(1, bytes.Length));
        memory.Add(value);
        Marshal.Copy(bytes, 0, value, bytes.Length);
        nint length = Marshal.AllocHGlobal(nint.Size);
        memory.Add(length);
        Marshal.WriteIntPtr(length, bytes.Length);
        Check(NativeOdbc.SQLBindParameter(_statement, number, InputParameter, valueType, parameterType, size, decimalDigits, value, bytes.Length, length));
    }

    private object? ReadValue(ushort number, short dataType)
    {
        if (OdbcTypes.IsBinary(dataType))
        {
            return ReadBytes(number, Binary, 0);
        }

        if (OdbcTypes.IsRealNumber(dataType))
        {
            short result = NativeOdbc.SQLGetData(_statement, number, DoubleNumber, _buffer, sizeof(double), out nint length);
            Check(result);
            return length == IsNull ? null : BitConverter.Int64BitsToDouble(Marshal.ReadInt64(_buffer));
        }

        byte[]? characters = ReadBytes(number, CharactersAsUtf16, sizeof(char));
        return characters is null ? null : OdbcTypes.Convert(Encoding.Unicode.GetString(characters), dataType);
    }

    // Oracle's driver counts a letter such as an emoji as one place, though it takes two. The terminator shows the real end.
    private int FindTerminator(int start, int end)
    {
        int place = start;
        while (place < end && Marshal.ReadInt16(_buffer, place) != 0)
        {
            place += sizeof(char);
        }

        return place;
    }

    // A long value comes in pieces, each as large as the buffer, which ends in a terminator for text.
    private byte[]? ReadBytes(ushort number, short targetType, int terminatorBytes)
    {
        const int PieceBytes = BufferBytes;
        using MemoryStream whole = new();
        while (true)
        {
            short result = NativeOdbc.SQLGetData(_statement, number, targetType, _buffer, PieceBytes, out nint available);
            if (result == NativeOdbc.NoData)
            {
                return whole.ToArray();
            }

            Check(result);
            if (available == IsNull)
            {
                return null;
            }

            int mostInOnePiece = PieceBytes - terminatorBytes;
            bool hasMore = available == TotalUnknown || available > mostInOnePiece;
            int length = hasMore ? mostInOnePiece : (int)available;
            if (!hasMore && terminatorBytes > 0)
            {
                length = FindTerminator(length, mostInOnePiece);
                hasMore = length == mostInOnePiece && result == NativeOdbc.SuccessWithInformation;
            }

            byte[] piece = new byte[length];
            Marshal.Copy(_buffer, piece, 0, piece.Length);
            whole.Write(piece);
            if (!hasMore)
            {
                return whole.ToArray();
            }
        }
    }
}
