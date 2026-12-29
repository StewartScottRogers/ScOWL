using ScOWL.Databases.Abstractions;
using ScOWL.Ontology;
using ScOWL.Rdf;

namespace ScOWL.Mapping;

/// <summary>
/// Finds the links to tables in merged ontology files. They are written in R2RML, the W3C's language for this.
/// Anything in R2RML that ScOWL does not support is refused, never skipped.
/// </summary>
public static class R2rmlReader
{
    private const string R2rml = "http://www.w3.org/ns/r2rml#";
    private const string LogicalTable = R2rml + "logicalTable";
    private const string TableNameTerm = R2rml + "tableName";
    private const string SqlQuery = R2rml + "sqlQuery";
    private const string SubjectMap = R2rml + "subjectMap";
    private const string Subject = R2rml + "subject";
    private const string Constant = R2rml + "constant";
    private const string Class = R2rml + "class";
    private const string PredicateObjectMap = R2rml + "predicateObjectMap";
    private const string Predicate = R2rml + "predicate";
    private const string PredicateMap = R2rml + "predicateMap";
    private const string Object = R2rml + "object";
    private const string ObjectMap = R2rml + "objectMap";
    private const string Template = R2rml + "template";
    private const string Column = R2rml + "column";
    private const string Datatype = R2rml + "datatype";
    private const string Language = R2rml + "language";
    private const string ParentTriplesMap = R2rml + "parentTriplesMap";
    private const string JoinCondition = R2rml + "joinCondition";
    private const string Child = R2rml + "child";
    private const string Parent = R2rml + "parent";

    /// <summary>Reads every link.</summary>
    /// <param name="graph">The merged files.</param>
    /// <returns>The links. There are none when no file has any.</returns>
    /// <exception cref="MappingException">A link is incomplete or not supported.</exception>
    /// <exception cref="OntologyConflictException">Two links contradict each other.</exception>
    public static DatabaseMapping Read(OntologyGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        (TableMap Map, SourcedTriple[] ValueOrigins)[] maps = graph.With(LogicalTable)
            .Concat(graph.With(SubjectMap))
            .Concat(graph.With(Subject))
            .Select(sourced => sourced.Triple.Subject)
            .Distinct()
            .Select(id => ReadTableMap(graph, id))
            .OrderBy(entry => entry.Map.Id, StringComparer.Ordinal)
            .ToArray();
        ThrowIfAPropertyHasTwoColumns(maps);

        HashSet<string> ids = [.. maps.Select(entry => entry.Map.Id)];
        LinkValue? lostLink = maps
            .SelectMany(entry => entry.Map.Properties)
            .Select(property => property.Value)
            .OfType<LinkValue>()
            .FirstOrDefault(link => !ids.Contains(link.ParentId));
        return lostLink is null
            ? new DatabaseMapping([.. maps.Select(entry => entry.Map)])
            : throw new MappingException($"A link points to {lostLink.ParentId}, which no file describes.");
    }

    private static (TableMap Map, SourcedTriple[] ValueOrigins) ReadTableMap(OntologyGraph graph, RdfTerm id)
    {
        RefuseOthers(graph, id, LogicalTable, SubjectMap, Subject, PredicateObjectMap);
        SourcedTriple logicalTable = One(graph, id, LogicalTable);
        RefuseSql(graph, logicalTable.Triple.Object);
        RefuseOthers(graph, logicalTable.Triple.Object, TableNameTerm);
        SourcedTriple tableName = One(graph, logicalTable.Triple.Object, TableNameTerm);
        TableName table = Parse(tableName, SqlIdentifier.ParseTable);

        (IriTemplate subject, IEnumerable<string> namedClasses) = ReadSubject(graph, id);
        ILookup<bool, (PropertyMap Property, SourcedTriple Origin)> statements = graph.About(id, PredicateObjectMap)
            .SelectMany(sourced => ReadProperties(graph, sourced.Triple.Object, sourced))
            .ToLookup(entry => entry.Property.Property == Vocabulary.RdfType);
        (PropertyMap Property, SourcedTriple Origin)[] properties = [.. statements[false]];
        string[] classes = namedClasses
            .Concat(statements[true].Select(entry => ClassOf(entry.Property.Value, entry.Origin)))
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToArray();
        TableMap map = new(id.ToString(), table, subject, classes, [.. properties.Select(entry => entry.Property)]);
        return (map, [.. properties.Select(entry => entry.Origin)]);
    }

    private static (IriTemplate Subject, IEnumerable<string> Classes) ReadSubject(OntologyGraph graph, RdfTerm id)
    {
        SourcedTriple? hasShortForm = graph.About(id, Subject).FirstOrDefault();
        if (hasShortForm is not null)
        {
            return graph.About(id, SubjectMap).Any()
                ? throw new MappingException($"{hasShortForm.Origin}: {id} needs only one of rr:subject and rr:subjectMap.")
                : (IriTemplate.Always(IriOf(One(graph, id, Subject))), []);
        }

        SourcedTriple subjectMap = One(graph, id, SubjectMap);
        RdfTerm node = subjectMap.Triple.Object;
        RefuseOthers(graph, node, Template, Constant, Class);
        IEnumerable<string> classes = graph.About(node, Class).Select(IriOf);
        if (!graph.About(node, Constant).Any())
        {
            return (Parse(One(graph, node, Template), IriTemplate.Parse), classes);
        }

        return graph.About(node, Template).Any()
            ? throw new MappingException($"{subjectMap.Origin}: a subjectMap needs exactly one of rr:template and rr:constant.")
            : (IriTemplate.Always(IriOf(One(graph, node, Constant))), classes);
    }

    // R2RML has two ways to name a class: rr:class, and rdf:type as a property with a fixed value.
    private static string ClassOf(ValueMap value, SourcedTriple origin) => value is ConstantValue { Term: Iri iri }
        ? iri.Value
        : throw new MappingException($"{origin.Origin}: ScOWL does not support a class that differs from row to row yet. Name one class with rr:class or rr:constant.");

    private static IEnumerable<(PropertyMap Property, SourcedTriple Origin)> ReadProperties(OntologyGraph graph, RdfTerm node, SourcedTriple owner)
    {
        RefuseOthers(graph, node, Predicate, PredicateMap, Object, ObjectMap);
        string[] predicates =
        [
            .. graph.About(node, Predicate).Select(IriOf),
            .. graph.About(node, PredicateMap).Select(map => IriOf(ReadConstant(graph, map.Triple.Object))),
        ];
        (ValueMap Value, SourcedTriple Origin)[] values =
        [
            .. graph.About(node, Object).Select(value => (CreateConstant(value), value)),
            .. graph.About(node, ObjectMap).Select(map => (ReadValue(graph, map), map)),
        ];
        if (predicates.Length == 0 || values.Length == 0)
        {
            throw new MappingException($"{owner.Origin}: a predicateObjectMap needs an rr:predicate and an rr:objectMap or rr:object.");
        }

        return predicates.SelectMany(predicate => values.Select(value =>
            (new PropertyMap(predicate, value.Value), value.Origin)));
    }

    private static SourcedTriple ReadConstant(OntologyGraph graph, RdfTerm node)
    {
        RefuseOthers(graph, node, Constant);
        return One(graph, node, Constant);
    }

    private static ValueMap CreateConstant(SourcedTriple sourced) => sourced.Triple.Object is Iri or Literal
        ? new ConstantValue(sourced.Triple.Object)
        : throw new MappingException($"{sourced.Origin}: rr:{OntologyModel.LastPartOf(sourced.Triple.Predicate.Value)} needs an IRI, a text or a number.");

    private static ValueMap ReadValue(OntologyGraph graph, SourcedTriple objectMap)
    {
        RdfTerm node = objectMap.Triple.Object;
        if (graph.About(node, Constant).Any())
        {
            return CreateConstant(ReadConstant(graph, node));
        }

        RefuseOthers(graph, node, Column, Datatype, Language, Template, ParentTriplesMap, JoinCondition);
        string[] kinds = new[] { Column, Template, ParentTriplesMap }.Where(kind => graph.About(node, kind).Any()).ToArray();
        return kinds switch
        {
            [Column] => new ColumnValue(
                SqlIdentifier.Unquote(TextOf(One(graph, node, Column))),
                graph.About(node, Datatype).Select(IriOf).FirstOrDefault(),
                graph.About(node, Language).Select(TextOf).FirstOrDefault()?.ToLowerInvariant()),
            [Template] => new TemplateValue(Parse(One(graph, node, Template), IriTemplate.Parse)),
            [ParentTriplesMap] => new LinkValue(
                One(graph, node, ParentTriplesMap).Triple.Object.ToString()!,
                [.. graph.About(node, JoinCondition).Select(join => ReadJoin(graph, join.Triple.Object))]),
            _ => throw new MappingException($"{objectMap.Origin}: an objectMap needs exactly one of rr:column, rr:template, rr:constant and rr:parentTriplesMap."),
        };
    }

    private static ColumnPair ReadJoin(OntologyGraph graph, RdfTerm node) => new(
        SqlIdentifier.Unquote(TextOf(One(graph, node, Child))),
        SqlIdentifier.Unquote(TextOf(One(graph, node, Parent))));

    private static void ThrowIfAPropertyHasTwoColumns((TableMap Map, SourcedTriple[] ValueOrigins)[] maps)
    {
        IEnumerable<(string Column, SourcedTriple Origin)[]> columnsByProperty = maps
            .SelectMany(entry => entry.Map.Properties.Zip(entry.ValueOrigins, (property, origin) => (entry.Map, property, origin)))
            .Where(item => item.property.Value is ColumnValue)
            .GroupBy(
                item => (item.Map.Table, item.Map.Subject, item.property.Property),
                item => (((ColumnValue)item.property.Value).Column, item.origin))
            .Select(group => group.DistinctBy(item => item.Column).ToArray());
        (string Column, SourcedTriple Origin)[]? conflict = columnsByProperty.FirstOrDefault(columns => columns.Length > 1);
        if (conflict is not null)
        {
            throw new OntologyConflictException(
                $"one property of one table is linked to both the column {conflict[0].Column} and the column {conflict[1].Column}",
                conflict[0].Origin,
                conflict[1].Origin);
        }
    }

    private static SourcedTriple One(OntologyGraph graph, RdfTerm subject, string predicate)
    {
        SourcedTriple[] found = graph.About(subject, predicate).Take(2).ToArray();
        return found switch
        {
            [SourcedTriple only] => only,
            [SourcedTriple first, SourcedTriple second] => throw new OntologyConflictException($"{subject} has two values for rr:{OntologyModel.LastPartOf(predicate)}", first, second),
            _ => throw new MappingException($"{PlaceOf(graph, subject)}: rr:{OntologyModel.LastPartOf(predicate)} is missing."),
        };
    }

    private static void RefuseOthers(OntologyGraph graph, RdfTerm subject, params string[] supported)
    {
        SourcedTriple? other = graph.About(subject)
            .FirstOrDefault(sourced => sourced.Triple.Predicate.Value.StartsWith(R2rml, StringComparison.Ordinal) && !supported.Contains(sourced.Triple.Predicate.Value));
        if (other is not null)
        {
            throw new MappingException($"{other.Origin}: ScOWL does not support rr:{OntologyModel.LastPartOf(other.Triple.Predicate.Value)} here yet.");
        }
    }

    // Not "yet": ScOWL promises that a database gets no SQL but the SELECTs that ScOWL writes. The README says more.
    private static void RefuseSql(OntologyGraph graph, RdfTerm logicalTable)
    {
        if (graph.About(logicalTable, SqlQuery).FirstOrDefault() is SourcedTriple query)
        {
            throw new MappingException($"{query.Origin}: ScOWL does not accept rr:sqlQuery, so that no SQL from a file can reach the database. Create a view with that query, and name the view with rr:tableName.");
        }
    }

    private static string PlaceOf(OntologyGraph graph, RdfTerm subject)
    {
        SourcedTriple? pointer = graph.About(subject).FirstOrDefault();
        return pointer is null ? $"The link {subject}" : pointer.Origin;
    }

    private static T Parse<T>(SourcedTriple sourced, Func<string, T> parse)
    {
        try
        {
            return parse(TextOf(sourced));
        }
        catch (FormatException exception)
        {
            throw new MappingException($"{sourced.Origin}: {exception.Message}.");
        }
    }

    private static string TextOf(SourcedTriple sourced) =>
        sourced.Triple.Object is Literal literal
            ? literal.Text
            : throw new MappingException($"{sourced.Origin}: rr:{OntologyModel.LastPartOf(sourced.Triple.Predicate.Value)} needs a text in quotes.");

    private static string IriOf(SourcedTriple sourced) =>
        sourced.Triple.Object is Iri iri
            ? iri.Value
            : throw new MappingException($"{sourced.Origin}: rr:{OntologyModel.LastPartOf(sourced.Triple.Predicate.Value)} needs an IRI.");
}
