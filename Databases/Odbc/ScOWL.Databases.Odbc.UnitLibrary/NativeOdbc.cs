using System.Reflection;
using System.Runtime.InteropServices;

namespace ScOWL.Databases.Odbc;

/// <summary>The functions of the operating system's ODBC driver manager that ScOWL calls.</summary>
internal static partial class NativeOdbc
{
    internal const short Success = 0;
    internal const short SuccessWithInformation = 1;
    internal const short NoData = 100;

    internal const short EnvironmentHandle = 1;
    internal const short ConnectionHandle = 2;
    internal const short StatementHandle = 3;

    private const string Library = "odbc";

    static NativeOdbc() => NativeLibrary.SetDllImportResolver(typeof(NativeOdbc).Assembly, Resolve);

    [LibraryImport(Library)]
    internal static partial short SQLAllocHandle(short handleType, nint inputHandle, out nint outputHandle);

    [LibraryImport(Library)]
    internal static partial short SQLFreeHandle(short handleType, nint handle);

    [LibraryImport(Library)]
    internal static partial short SQLSetEnvAttr(nint environment, int attribute, nint value, int length);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial short SQLDriversW(
        nint environment, ushort direction, [Out] char[] description, short descriptionCapacity, out short descriptionLength, nint attributes, short attributesCapacity, nint attributesLength);

    [LibraryImport(Library)]
    internal static partial short SQLSetConnectAttrW(nint connection, int attribute, nint value, int length);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial short SQLDriverConnectW(
        nint connection, nint window, string connectionString, short length, nint completed, short completedCapacity, nint completedLength, ushort completion);

    [LibraryImport(Library)]
    internal static partial short SQLEndTran(short handleType, nint handle, short completion);

    [LibraryImport(Library)]
    internal static partial short SQLDisconnect(nint connection);

    [LibraryImport(Library)]
    internal static partial short SQLCancel(nint statement);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial short SQLExecDirectW(nint statement, string text, int length);

    [LibraryImport(Library)]
    internal static partial short SQLBindParameter(
        nint statement, ushort number, short direction, short valueType, short parameterType, nuint columnSize, short decimalDigits, nint value, nint capacity, nint lengthOrIndicator);

    [LibraryImport(Library)]
    internal static partial short SQLNumResultCols(nint statement, out short count);

    [LibraryImport(Library)]
    internal static partial short SQLDescribeColW(
        nint statement, ushort number, nint name, short nameCapacity, nint nameLength, out short dataType, out nuint size, out short decimalDigits, out short nullable);

    [LibraryImport(Library)]
    internal static partial short SQLFetch(nint statement);

    [LibraryImport(Library)]
    internal static partial short SQLGetData(nint statement, ushort number, short targetType, nint value, nint capacity, out nint lengthOrIndicator);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial short SQLGetDiagRecW(
        short handleType, nint handle, short record, [Out] char[] state, out int nativeError, [Out] char[] message, short messageCapacity, out short messageLength);

    private static nint Resolve(string name, Assembly assembly, DllImportSearchPath? searchPath)
    {
        string[] fileNames = OperatingSystem.IsWindows() ? ["odbc32.dll"]
            : OperatingSystem.IsMacOS() ? ["libodbc.2.dylib", "/opt/homebrew/lib/libodbc.2.dylib", "/usr/local/lib/libodbc.2.dylib"]
            : ["libodbc.so.2", "libodbc.so.1", "libodbc.so"];
        foreach (string fileName in fileNames)
        {
            if (NativeLibrary.TryLoad(fileName, out nint handle))
            {
                return handle;
            }
        }

        return nint.Zero;
    }
}
