using ScOWL.Rdf;

namespace ScOWL.Query;

/// <summary>Knows the datatypes that XSD has for numbers.</summary>
internal static class NumberDatatypes
{
    private const string Xsd = "http://www.w3.org/2001/XMLSchema#";

    /// <summary>
    /// Finds which of xsd:integer, xsd:decimal and xsd:double ScOWL calculates with for a datatype, or null when it is not
    /// for numbers. An xsd:float counts as an xsd:double, which holds every value that it can have.
    /// </summary>
    internal static string? GeneralOf(string? datatype) => datatype switch
    {
        Vocabulary.XsdInteger => Vocabulary.XsdInteger,
        Xsd + "long" or Xsd + "int" or Xsd + "short" or Xsd + "byte" => Vocabulary.XsdInteger,
        Xsd + "nonNegativeInteger" or Xsd + "positiveInteger" or Xsd + "nonPositiveInteger" or Xsd + "negativeInteger" => Vocabulary.XsdInteger,
        Xsd + "unsignedLong" or Xsd + "unsignedInt" or Xsd + "unsignedShort" or Xsd + "unsignedByte" => Vocabulary.XsdInteger,
        Vocabulary.XsdDecimal => Vocabulary.XsdDecimal,
        Vocabulary.XsdDouble or Xsd + "float" => Vocabulary.XsdDouble,
        _ => null,
    };
}
