using ScOWL.Databases.Abstractions;

namespace ScOWL.Query;

/// <summary>Counts the parts of what goes into a query, so that a small question cannot make an endless one.</summary>
internal static class QuerySize
{
    internal static int Of(Operand operand) => operand switch
    {
        ArithmeticOperand arithmetic => 1 + Of(arithmetic.Left) + Of(arithmetic.Right),
        JoinedTextOperand joined => 1 + joined.Parts.Sum(Of),
        LetterCaseOperand letters => 1 + Of(letters.Text),
        SubstringOperand part => 1 + Of(part.Text) + Of(part.Start) + (part.Length is null ? 0 : Of(part.Length)),
        TextLengthOperand length => 1 + Of(length.Text),
        AbsoluteOperand absolute => 1 + Of(absolute.Number),
        RoundedOperand rounded => 1 + Of(rounded.Number),
        DatePartOperand part => 1 + Of(part.Date),
        ReplacedTextOperand replaced => 3 + Of(replaced.Text),
        // A database can write the text up to three times: to see that it is a number, and to read it.
        TextNumberOperand number => 1 + (3 * Of(number.Text)),
        _ => 1,
    };

    internal static int Of(Condition condition) => condition switch
    {
        Comparison comparison => 1 + Of(comparison.Left) + Of(comparison.Right),
        TextMatch match => 1 + Of(match.Whole) + Of(match.Part),
        IsNumberText number => 1 + (2 * Of(number.Text)),
        IsWholeNumber whole => 1 + (2 * Of(whole.Number)),
        AllOf all => 1 + all.Conditions.Sum(Of),
        AnyOf any => 1 + any.Conditions.Sum(Of),
        Not not => 1 + Of(not.Condition),
        _ => 1,
    };
}
