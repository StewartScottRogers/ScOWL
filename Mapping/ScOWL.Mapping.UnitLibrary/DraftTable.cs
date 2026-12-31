using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Mapping;

/// <summary>What a draft says about one table.</summary>
/// <param name="table">The table.</param>
/// <param name="name">The name of its class.</param>
/// <param name="primaryKey">Its primary key.</param>
/// <param name="columns">Its columns.</param>
/// <param name="links">Its foreign keys to tables that are in the draft.</param>
/// <param name="classNames">The name of the class of each table in the draft.</param>
internal sealed partial class DraftTable(
    TableName table,
    string name,
    PrimaryKey primaryKey,
    IReadOnlyList<DatabaseColumn> columns,
    IReadOnlyList<ForeignKey> links,
    IReadOnlyDictionary<TableName, string> classNames)
{
    internal void Write(string start, TextWriter output)
    {
        DraftNames names = new();
        (DatabaseColumn Column, string Property)[] values = [.. columns.Select(column => (column, $"{name}.{names.Add(column.Name)}"))];
        DraftNames linkNames = new();
        (ForeignKey Key, string Property)[] things = [.. links.Select(key => (key, $"{name}.ref-{linkNames.Add(string.Join('_', key.Columns))}"))];

        output.WriteLine();
        output.WriteLine($"db:{name} a owl:Class ;");
        output.WriteLine($"    rdfs:label {Quote(table.Name)} .");
        foreach ((DatabaseColumn column, string property) in values)
        {
            output.WriteLine();
            output.WriteLine($"db:{property} a owl:DatatypeProperty ;");
            output.WriteLine($"    rdfs:label {Quote(column.Name)} ;");
            string range = DatatypeOf(column.DataType) is string datatype ? $" ;{Environment.NewLine}    rdfs:range {datatype} ." : " .";
            output.WriteLine($"    rdfs:domain db:{name}{range}");
        }

        foreach ((ForeignKey key, string property) in things)
        {
            output.WriteLine();
            output.WriteLine($"db:{property} a owl:ObjectProperty ;");
            output.WriteLine($"    rdfs:label {Quote($"{key.Parent.Name} by {string.Join(", ", key.Columns)}")} ;");
            output.WriteLine($"    rdfs:domain db:{name} ;");
            output.WriteLine($"    rdfs:range db:{classNames[key.Parent]} .");
        }

        output.WriteLine();
        output.WriteLine($"map:{name}");
        output.WriteLine($"    rr:logicalTable [ rr:tableName {Quote(SqlIdentifier.Write(table))} ] ;");
        output.Write($"    rr:subjectMap [ rr:template {Quote(WriteTemplate(start))} ; rr:class db:{name} ]");
        string[] places =
        [
            .. values.Select(value => $"[ rr:predicate db:{value.Property} ; rr:objectMap [ rr:column {Quote(SqlIdentifier.Write(value.Column.Name))} ] ]"),
            .. things.Select(thing => $"[ rr:predicate db:{thing.Property} ; rr:objectMap [ rr:parentTriplesMap map:{classNames[thing.Key.Parent]} ; {WriteJoins(thing.Key)} ] ]"),
        ];
        output.WriteLine(" ;");
        output.WriteLine("    rr:predicateObjectMap");
        output.WriteLine($"        {string.Join($" ,{Environment.NewLine}        ", places)} .");
    }

    private string WriteTemplate(string start) =>
        $"{start}{name}/{string.Join('/', primaryKey.Columns.Select(column => $"{{{EscapeBraces(SqlIdentifier.Write(column))}}}"))}";

    private static string EscapeBraces(string column) =>
        column.Replace("\\", @"\\", StringComparison.Ordinal).Replace("{", @"\{", StringComparison.Ordinal).Replace("}", @"\}", StringComparison.Ordinal);

    private static string WriteJoins(ForeignKey key) => string.Join(" ; ", key.Columns.Zip(key.ParentColumns, (child, parent) =>
        $"rr:joinCondition [ rr:child {Quote(SqlIdentifier.Write(child))} ; rr:parent {Quote(SqlIdentifier.Write(parent))} ]"));

    private static string Quote(string text)
    {
        StringBuilder quoted = new("\"");
        foreach (char character in text)
        {
            quoted.Append(character switch
            {
                '"' => "\\\"",
                '\\' => @"\\",
                _ when char.IsControl(character) => $@"\u{(int)character:X4}",
                _ => character.ToString(CultureInfo.InvariantCulture),
            });
        }

        return quoted.Append('"').ToString();
    }

    // Dates are left out: what one database calls a DATE or a TIMESTAMP is something else in another.
    private static string? DatatypeOf(string dataType)
    {
        Match type = PlainType().Match(dataType);
        return type.Groups["name"].Value.ToUpperInvariant() switch
        {
            "TINYINT" when type.Groups["size"].Value == "1" => null,
            "TINYINT" or "SMALLINT" or "MEDIUMINT" or "INT" or "INTEGER" or "BIGINT" => "xsd:integer",
            "NUMBER" when type.Groups["size"] is { Success: true, Value: string size } && (!size.Contains(',', StringComparison.Ordinal) || size.EndsWith(",0", StringComparison.Ordinal)) => "xsd:integer",
            "NUMBER" or "DECIMAL" or "NUMERIC" or "MONEY" or "SMALLMONEY" => "xsd:decimal",
            "REAL" or "FLOAT" or "DOUBLE" or "DOUBLE PRECISION" or "BINARY_FLOAT" or "BINARY_DOUBLE" => "xsd:double",
            "BOOLEAN" => "xsd:boolean",
            "CHAR" or "VARCHAR" or "NCHAR" or "NVARCHAR" or "VARCHAR2" or "NVARCHAR2" or "TEXT" or "CHARACTER VARYING" or "CHARACTER" => "xsd:string",
            _ => null,
        };
    }

    // An array of numbers, such as integer[], is no number.
    [GeneratedRegex(@"^(?<name>[A-Za-z0-9_]+( (?!unsigned)[A-Za-z]+)?)( ?\((?<size>[^)]*)\))?( unsigned)?$", RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant)]
    private static partial Regex PlainType();
}
