using System.Reflection;
using System.Runtime.InteropServices;

namespace ScOWL.Databases.DuckDb;

/// <summary>The functions of DuckDB's own library that ScOWL calls.</summary>
internal static partial class NativeDuckDb
{
    internal const int Ok = 0;

    private const string Library = "duckdb";

    static NativeDuckDb() => NativeLibrary.SetDllImportResolver(typeof(NativeDuckDb).Assembly, Resolve);

    /// <summary>DuckDB's own record of an answer. ScOWL only passes it on.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct Answer
    {
        private readonly ulong _columnCount;
        private readonly ulong _rowCount;
        private readonly ulong _rowsChanged;
        private readonly nint _columns;
        private readonly nint _error;
        private readonly nint _data;
    }

    [LibraryImport(Library)]
    internal static partial int duckdb_create_config(out nint config);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int duckdb_set_config(nint config, string name, string value);

    [LibraryImport(Library)]
    internal static partial void duckdb_destroy_config(ref nint config);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int duckdb_open_ext(string path, out nint database, nint config, out nint error);

    [LibraryImport(Library)]
    internal static partial void duckdb_close(ref nint database);

    [LibraryImport(Library)]
    internal static partial int duckdb_connect(nint database, out nint connection);

    [LibraryImport(Library)]
    internal static partial void duckdb_interrupt(nint connection);

    [LibraryImport(Library)]
    internal static partial void duckdb_disconnect(ref nint connection);

    [LibraryImport(Library)]
    internal static partial void duckdb_free(nint memory);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int duckdb_prepare(nint connection, string sql, out nint statement);

    [LibraryImport(Library)]
    internal static partial nint duckdb_prepare_error(nint statement);

    [LibraryImport(Library)]
    internal static partial void duckdb_destroy_prepare(ref nint statement);

    [LibraryImport(Library)]
    internal static partial ulong duckdb_prepared_statement_column_count(nint statement);

    [LibraryImport(Library)]
    internal static partial int duckdb_prepared_statement_column_type(nint statement, ulong column);

    [LibraryImport(Library)]
    internal static partial int duckdb_bind_int64(nint statement, ulong number, long value);

    [LibraryImport(Library)]
    internal static partial int duckdb_bind_double(nint statement, ulong number, double value);

    [LibraryImport(Library)]
    internal static partial int duckdb_bind_boolean(nint statement, ulong number, byte value);

    [LibraryImport(Library)]
    internal static partial int duckdb_bind_varchar_length(nint statement, ulong number, byte[] value, ulong length);

    // The other way to run a statement keeps the whole answer in memory. DuckDB plans to remove this one, but has none in
    // its place yet.
    [LibraryImport(Library)]
    internal static partial int duckdb_execute_prepared_streaming(nint statement, out Answer answer);

    [LibraryImport(Library)]
    internal static partial nint duckdb_result_error(ref Answer answer);

    [LibraryImport(Library)]
    internal static partial void duckdb_destroy_result(ref Answer answer);

    [LibraryImport(Library)]
    internal static partial ulong duckdb_column_count(ref Answer answer);

    [LibraryImport(Library)]
    internal static partial nint duckdb_column_logical_type(ref Answer answer, ulong column);

    [LibraryImport(Library)]
    internal static partial int duckdb_get_type_id(nint type);

    [LibraryImport(Library)]
    internal static partial byte duckdb_decimal_scale(nint type);

    [LibraryImport(Library)]
    internal static partial int duckdb_decimal_internal_type(nint type);

    [LibraryImport(Library)]
    internal static partial void duckdb_destroy_logical_type(ref nint type);

    [LibraryImport(Library)]
    internal static partial nint duckdb_fetch_chunk(Answer answer);

    [LibraryImport(Library)]
    internal static partial void duckdb_destroy_data_chunk(ref nint chunk);

    [LibraryImport(Library)]
    internal static partial ulong duckdb_data_chunk_get_size(nint chunk);

    [LibraryImport(Library)]
    internal static partial nint duckdb_data_chunk_get_vector(nint chunk, ulong column);

    [LibraryImport(Library)]
    internal static partial nint duckdb_vector_get_data(nint vector);

    [LibraryImport(Library)]
    internal static partial nint duckdb_vector_get_validity(nint vector);

    // Windows would also look in the folder that somebody happens to work in, where anybody could have put a file.
    private static nint Resolve(string name, Assembly assembly, DllImportSearchPath? searchPath)
    {
        string fileName = OperatingSystem.IsWindows() ? "duckdb.dll" : OperatingSystem.IsMacOS() ? "libduckdb.dylib" : "libduckdb.so";
        string[] folders = OperatingSystem.IsWindows() ? (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator)
            : OperatingSystem.IsMacOS() ? ["/opt/homebrew/lib", "/usr/local/lib"]
            : ["/usr/local/lib"];
        IEnumerable<string> places = folders.Where(Path.IsPathFullyQualified).Prepend(AppContext.BaseDirectory).Select(folder => Path.Combine(folder, fileName));
        foreach (string place in OperatingSystem.IsWindows() ? places : places.Append(fileName))
        {
            if (NativeLibrary.TryLoad(place, out nint handle))
            {
                return handle;
            }
        }

        // Without this, .NET would go on looking in places of its own.
        throw new DllNotFoundException(fileName);
    }
}
