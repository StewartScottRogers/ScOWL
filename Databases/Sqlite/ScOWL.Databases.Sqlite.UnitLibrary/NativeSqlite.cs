using System.Reflection;
using System.Runtime.InteropServices;

namespace ScOWL.Databases.Sqlite;

/// <summary>The functions of the operating system's SQLite library that ScOWL calls.</summary>
internal static partial class NativeSqlite
{
    internal const int Ok = 0;
    internal const int Row = 100;
    internal const int Done = 101;

    internal const int OpenReadOnly = 0x1;
    internal const int OpenReadWrite = 0x2;
    internal const int OpenCreate = 0x4;

    internal const int Utf8 = 0x1;
    internal const int AlwaysGivesTheSame = 0x800;

    internal const int IntegerValue = 1;
    internal const int RealValue = 2;
    internal const int TextValue = 3;
    internal const int BlobValue = 4;
    internal const int NullValue = 5;

    /// <summary>Tells SQLite to copy a value, because its memory is about to go.</summary>
    internal const nint CopyIt = -1;

    private const string Library = "sqlite3";

    static NativeSqlite() => NativeLibrary.SetDllImportResolver(typeof(NativeSqlite).Assembly, Resolve);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int sqlite3_open_v2(string fileName, out nint database, int flags, nint module);

    [LibraryImport(Library)]
    internal static partial int sqlite3_close_v2(nint database);

    [LibraryImport(Library)]
    internal static partial int sqlite3_busy_timeout(nint database, int milliseconds);

    [LibraryImport(Library)]
    internal static partial nint sqlite3_errmsg(nint database);

    [LibraryImport(Library)]
    internal static partial int sqlite3_prepare_v2(nint database, byte[] sql, int length, out nint statement, nint rest);

    [LibraryImport(Library)]
    internal static partial int sqlite3_finalize(nint statement);

    [LibraryImport(Library)]
    internal static partial void sqlite3_interrupt(nint database);

    [LibraryImport(Library)]
    internal static partial int sqlite3_step(nint statement);

    [LibraryImport(Library)]
    internal static partial int sqlite3_bind_int64(nint statement, int number, long value);

    [LibraryImport(Library)]
    internal static partial int sqlite3_bind_double(nint statement, int number, double value);

    [LibraryImport(Library)]
    internal static partial int sqlite3_bind_text(nint statement, int number, byte[] value, int length, nint destructor);

    [LibraryImport(Library)]
    internal static partial int sqlite3_column_count(nint statement);

    [LibraryImport(Library)]
    internal static partial int sqlite3_column_type(nint statement, int column);

    [LibraryImport(Library)]
    internal static partial long sqlite3_column_int64(nint statement, int column);

    [LibraryImport(Library)]
    internal static partial double sqlite3_column_double(nint statement, int column);

    [LibraryImport(Library)]
    internal static partial nint sqlite3_column_text(nint statement, int column);

    [LibraryImport(Library)]
    internal static partial nint sqlite3_column_blob(nint statement, int column);

    [LibraryImport(Library)]
    internal static partial int sqlite3_column_bytes(nint statement, int column);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static unsafe partial int sqlite3_create_function_v2(
        nint database,
        string name,
        int argumentCount,
        int flags,
        nint data,
        delegate* unmanaged[Cdecl]<nint, int, nint*, void> function,
        nint step,
        nint final,
        nint destroy);

    [LibraryImport(Library)]
    internal static partial nint sqlite3_value_text(nint value);

    [LibraryImport(Library)]
    internal static partial int sqlite3_value_bytes(nint value);

    [LibraryImport(Library)]
    internal static partial int sqlite3_value_type(nint value);

    [LibraryImport(Library)]
    internal static partial double sqlite3_value_double(nint value);

    [LibraryImport(Library)]
    internal static partial void sqlite3_result_value(nint context, nint value);

    [LibraryImport(Library)]
    internal static partial void sqlite3_result_int64(nint context, long number);

    [LibraryImport(Library)]
    internal static partial void sqlite3_result_double(nint context, double number);

    [LibraryImport(Library)]
    internal static partial void sqlite3_result_text(nint context, byte[] text, int length, nint destructor);

    // Windows has a copy of its own, called winsqlite3.
    private static nint Resolve(string name, Assembly assembly, DllImportSearchPath? searchPath)
    {
        string[] fileNames = OperatingSystem.IsWindows() ? ["winsqlite3.dll"]
            : OperatingSystem.IsMacOS() ? ["/usr/lib/libsqlite3.dylib", "libsqlite3.dylib"]
            : ["libsqlite3.so.0", "libsqlite3.so"];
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
