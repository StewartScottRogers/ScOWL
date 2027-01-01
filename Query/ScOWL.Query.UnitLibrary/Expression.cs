using ScOWL.Databases.Abstractions;

namespace ScOWL.Query;

/// <summary>Something to work out for each match: a value, or whether something holds.</summary>
public abstract record Expression
{
    /// <summary>Lists the variables it uses.</summary>
    /// <returns>Their names.</returns>
    public abstract IEnumerable<string> Variables();
}

/// <summary>A variable or a fixed term.</summary>
/// <param name="Term">The term.</param>
public sealed record TermExpression(QuestionTerm Term) : Expression
{
    /// <inheritdoc/>
    public override IEnumerable<string> Variables() => Term is Variable variable ? [variable.Name] : [];
}

/// <summary>Two values compare as asked.</summary>
/// <param name="Left">The left side.</param>
/// <param name="Operator">How the sides compare.</param>
/// <param name="Right">The right side.</param>
public sealed record ComparisonExpression(Expression Left, ComparisonOperator Operator, Expression Right) : Expression
{
    /// <inheritdoc/>
    public override IEnumerable<string> Variables() => Left.Variables().Concat(Right.Variables());
}

/// <summary>Two numbers added, subtracted, multiplied or divided. Dividing by zero is an error.</summary>
/// <param name="Left">The left side.</param>
/// <param name="Operator">What to do with them.</param>
/// <param name="Right">The right side.</param>
public sealed record ArithmeticExpression(Expression Left, ArithmeticOperator Operator, Expression Right) : Expression
{
    /// <inheritdoc/>
    public override IEnumerable<string> Variables() => Left.Variables().Concat(Right.Variables());
}

/// <summary>All of these hold.</summary>
/// <param name="Parts">The parts.</param>
public sealed record AndExpression(IReadOnlyList<Expression> Parts) : Expression
{
    /// <inheritdoc/>
    public override IEnumerable<string> Variables() => Parts.SelectMany(part => part.Variables());
}

/// <summary>At least one of these holds.</summary>
/// <param name="Parts">The parts.</param>
public sealed record OrExpression(IReadOnlyList<Expression> Parts) : Expression
{
    /// <inheritdoc/>
    public override IEnumerable<string> Variables() => Parts.SelectMany(part => part.Variables());
}

/// <summary>This does not hold.</summary>
/// <param name="Part">The part.</param>
public sealed record NotExpression(Expression Part) : Expression
{
    /// <inheritdoc/>
    public override IEnumerable<string> Variables() => Part.Variables();
}

/// <summary>
/// EXISTS: whether a group matches, once the variables that the match has a value for are replaced by those values
/// (SPARQL 1.1, sections 17.4.1.4 and 18.6). It is never an error.
/// </summary>
/// <param name="Group">The group.</param>
public sealed record ExistsExpression(Group Group) : Expression
{
    /// <summary>Lists no variables: the group needs none from outside, and gives none to it.</summary>
    /// <returns>Nothing.</returns>
    public override IEnumerable<string> Variables() => [];
}

/// <summary>A function of other values.</summary>
/// <param name="Function">The function.</param>
/// <param name="Arguments">What it works on. The parser sees to it that there are as many as the function takes.</param>
public sealed record FunctionExpression(QuestionFunction Function, IReadOnlyList<Expression> Arguments) : Expression
{
    /// <inheritdoc/>
    public override IEnumerable<string> Variables() => Arguments.SelectMany(argument => argument.Variables());
}

/// <summary>The functions that a question can use.</summary>
public enum QuestionFunction
{
    /// <summary>BOUND: whether a variable has a value.</summary>
    HasValue,

    /// <summary>CONTAINS: whether a text has another one in it.</summary>
    Contains,

    /// <summary>STRSTARTS: whether a text starts with another one.</summary>
    StartsWith,

    /// <summary>STRENDS: whether a text ends with another one.</summary>
    EndsWith,

    /// <summary>LCASE: a text in small letters.</summary>
    LowerCase,

    /// <summary>UCASE: a text in capitals.</summary>
    UpperCase,

    /// <summary>STR: a text without its language.</summary>
    PlainText,

    /// <summary>LANG: the language of a text, or an empty text.</summary>
    Language,

    /// <summary>CONCAT: texts one after another.</summary>
    Concatenate,

    /// <summary>COALESCE: the first of some values that is there and no error.</summary>
    FirstValue,

    /// <summary>IF: the second value where the first holds, and otherwise the third.</summary>
    Choose,

    /// <summary>STRLEN: how many characters a text has.</summary>
    TextLength,

    /// <summary>SUBSTR: a part of a text, from a place that counts from 1, and of a length when there is one.</summary>
    Substring,

    /// <summary>ABS: a number without its sign.</summary>
    Absolute,

    /// <summary>ROUND: the nearest number without a fraction, and the larger one of two that are equally near.</summary>
    Round,

    /// <summary>YEAR: the year of a date.</summary>
    Year,

    /// <summary>MONTH: the month of a date.</summary>
    Month,

    /// <summary>DAY: the day of the month of a date.</summary>
    Day,

    /// <summary>REPLACE: a text with a plain text in it replaced by another one.</summary>
    Replace,

    /// <summary>CEIL: the smallest number without a fraction that is not smaller.</summary>
    Ceiling,

    /// <summary>FLOOR: the largest number without a fraction that is not larger.</summary>
    Floor,

    /// <summary>xsd:integer: the value as a whole number, without its fraction.</summary>
    ToInteger,

    /// <summary>xsd:decimal: the value as an exact number.</summary>
    ToDecimal,

    /// <summary>xsd:double: the value as a floating-point number.</summary>
    ToDouble,

    /// <summary>xsd:string: the value as a text.</summary>
    ToText,
}
