using System.IO.Compression;
using System.Security.Cryptography;

namespace ScOWL.Nest.UnitTests;

[TestClass]
public sealed class ExportLoadTests
{
    [TestMethod]
    [DataRow("sqlite")]
    [DataRow("duckdb")]
    public async Task ExportedRowsAreLoadedAndEveryValueIsCompared(string name)
    {
        NestStorage storage = new(Directory.CreateTempSubdirectory("nest-export-").FullName);
        string zip = storage.PathTo("downloads", "made.zip");
        await using (FileStream file = File.Create(zip))
        {
            using ZipArchive made = new(file, ZipArchiveMode.Create);
            Add(made, "Shop.Customer", ["Id", "Name", "Active", "Since", "Total"],
                ["1", "Zoë, \"the first\"\r\nsecond line", "true", "2025-01-02 03:04:05+02", "12.5000"],
                ["2", string.Empty, "0", "9999-12-31T23:59:59.9999999", null],
                ["3", null, null, null, "-0.0100"]);
        }

        string sha = Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(zip)));
        File.Move(zip, storage.PathTo("downloads", $"{sha}.zip"));
        Dataset source = new(
            "made",
            storage.Root,
            new DatasetDescription("Made", "Made", "MIT", [], new DatasetBackup("sqlserver", "Made", "https://example.invalid/made.bak", "0"), Export: new("https://example.invalid/made.zip", sha)),
            [
                new DatasetTable(
                    "Shop.Customer",
                    3,
                    [new("Id", "int"), new("Name", "nvarchar(max)", true), new("Active", "bit", true), new("Since", "datetime2", true), new("Total", "money", true)],
                    ["Id"]),
            ]);
        FileEngine engine = name == "sqlite" ? new SqliteEngine(storage) : new DuckDbEngine(storage);
        Dataset held = source.For(name);

        await engine.PrepareAsync(held);
        RunningDatabase database = await engine.StartAsync(held, "test", 1, TimeSpan.FromMinutes(1));
        DatabaseCheck check = new(engine, held, database, storage);
        IReadOnlyList<string> wrong = await check.RunAsync();
        await engine.StopAsync(database);

        Assert.IsEmpty(wrong, string.Join(". ", wrong));
        Assert.AreEqual(3, check.RowsCompared);
        Directory.Delete(storage.Root, recursive: true);
    }

    private static void Add(ZipArchive zip, string table, params string?[][] rows)
    {
        using StreamWriter csv = new(zip.CreateEntry($"{table}.csv").Open());
        foreach (string?[] row in rows)
        {
            RowFiles.Write(csv, row);
        }
    }
}
