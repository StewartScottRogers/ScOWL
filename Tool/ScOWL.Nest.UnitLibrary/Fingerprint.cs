using System.Security.Cryptography;
using System.Text;

namespace ScOWL.Nest;

/// <summary>
/// Names what was built after everything that went into it. So a change to the data makes a new image or file,
/// and an old one is never taken for it.
/// </summary>
public static class Fingerprint
{
    // Raise this when the code changes how downloaded rows are read. The text below cannot show that, because it is made
    // without the download.
    private const string RowReader = "rows 2";

    /// <summary>Gives the fingerprint of a dataset in one engine, without downloading anything.</summary>
    /// <param name="dataset">The dataset.</param>
    /// <param name="dialect">The engine's SQL.</param>
    /// <param name="others">What else goes into it, as text.</param>
    /// <returns>Twelve characters.</returns>
    public static string Of(Dataset dataset, SqlDialect dialect, params IEnumerable<string> others)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        ArgumentNullException.ThrowIfNull(dialect);
        DatasetDescription description = dataset.Description;
        string? elsewhere = description.Backup?.Sha256 ?? (description.Download is { } download ? $"{download.Sha256} {download.CleanText} {RowReader}" : null)
            ?? (description.Export is { } export ? $"{export.Sha256} {RowReader}" : null);
        IEnumerable<string> data = description.Backup is not null
            ? []
            : dialect.WriteStatements(dataset, elsewhere is null ? dataset.ReadRows(null) : null);
        string everything = string.Join('\n', [.. others, .. data, elsewhere ?? string.Empty]).ReplaceLineEndings("\n");
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(everything)))[..12];
    }
}
