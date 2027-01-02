namespace ScOWL.Commands;

/// <summary>Tells whether the type of a column can hold the values of a datatype.</summary>
internal static class ColumnFit
{
    private const string Xsd = "http://www.w3.org/2001/XMLSchema#";

    /// <summary>
    /// Tells whether a column of a type holds no values of a datatype. Where that is not certain, it says no: a column of
    /// texts can hold a date, and a type or a datatype that is not known here can hold anything.
    /// </summary>
    /// <param name="columnType">The type as the database names it.</param>
    /// <param name="datatype">The IRI of the datatype.</param>
    /// <param name="dateHoldsTime">Whether a DATE of this database also holds a time of day, as Oracle's does.</param>
    internal static bool IsWrong(string columnType, string datatype, bool dateHoldsTime)
    {
        string type = columnType.ToUpperInvariant();
        string name = type.Split('(', ' ')[0];
        bool isTruth = name is "BOOL" or "BOOLEAN" or "BIT" || type.StartsWith("TINYINT(1)", StringComparison.Ordinal) || type is "NUMBER(1,0)";
        bool isWhole = name is "INT" or "INTEGER" or "BIGINT" or "SMALLINT" or "TINYINT" or "MEDIUMINT" or "INT2" or "INT4" or "INT8" or "HUGEINT";
        bool isFraction = name is "DECIMAL" or "NUMERIC" or "MONEY" or "SMALLMONEY" or "NUMBER";
        bool isReal = name is "REAL" or "FLOAT" or "DOUBLE" or "BINARY_FLOAT" or "BINARY_DOUBLE";
        bool isDate = name == "DATE" && !dateHoldsTime;
        bool isMoment = name is "DATETIME" or "DATETIME2" or "SMALLDATETIME" or "DATETIMEOFFSET" || (name == "TIMESTAMP" && type != "TIMESTAMP(8)");
        bool isTime = name == "TIME";
        bool isBinary = name is "BLOB" or "BINARY" or "VARBINARY" or "BYTEA" or "IMAGE" or "RAW";
        bool isDay = isDate || isMoment || (name == "DATE" && dateHoldsTime);
        bool isNumber = isWhole || isFraction || isReal;

        return datatype switch
        {
            Xsd + "boolean" => !isTruth && (isNumber || isDay || isTime || isBinary),
            Xsd + "dateTime" => isDate || isTime || isNumber || isBinary,
            Xsd + "date" => isMoment || isTime || isNumber || isBinary,
            Xsd + "time" => isDay || isNumber || isBinary,
            Xsd + "integer" or Xsd + "int" or Xsd + "long" or Xsd + "short" or Xsd + "byte" or Xsd + "positiveInteger" or Xsd + "nonNegativeInteger"
                => isReal || isDay || isTime || isBinary,
            Xsd + "decimal" or Xsd + "double" or Xsd + "float" => isDay || isTime || isBinary,
            _ => false,
        };
    }
}
