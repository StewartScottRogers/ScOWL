-- Writes the tables of a database as JSON, for a dataset's tables.json. Docs/Adding.md says how to run it.
SET NOCOUNT ON;
SELECT
    s.name + '.' + t.name AS [name],
    (SELECT SUM(p.rows) FROM sys.partitions p WHERE p.object_id = t.object_id AND p.index_id IN (0, 1)) AS [rows],
    (SELECT
        c.name AS [name],
        b.name + CASE
            WHEN b.name IN ('nvarchar', 'nchar') THEN '(' + IIF(c.max_length = -1, 'max', CONVERT(varchar(10), c.max_length / 2)) + ')'
            WHEN b.name IN ('varchar', 'char', 'varbinary', 'binary') THEN '(' + IIF(c.max_length = -1, 'max', CONVERT(varchar(10), c.max_length)) + ')'
            WHEN b.name IN ('decimal', 'numeric') THEN '(' + CONVERT(varchar(10), c.precision) + ',' + CONVERT(varchar(10), c.scale) + ')'
            ELSE '' END AS [type],
        IIF(c.is_nullable = 1, CONVERT(bit, 1), NULL) AS [nullable]
     FROM sys.columns c
     JOIN sys.types u ON u.user_type_id = c.user_type_id
     JOIN sys.types b ON b.user_type_id = IIF(u.is_assembly_type = 1, u.user_type_id, u.system_type_id)
     WHERE c.object_id = t.object_id ORDER BY c.column_id FOR JSON PATH) AS [columns],
    (SELECT c.name AS [name]
     FROM sys.indexes i JOIN sys.index_columns k ON k.object_id = i.object_id AND k.index_id = i.index_id
     JOIN sys.columns c ON c.object_id = k.object_id AND c.column_id = k.column_id
     WHERE i.object_id = t.object_id AND i.is_primary_key = 1 ORDER BY k.key_ordinal FOR JSON PATH) AS [primaryKey],
    (SELECT f.name AS [link], c.name AS [column], rs.name + '.' + rt.name AS [table], rc.name AS [references]
     FROM sys.foreign_keys f JOIN sys.foreign_key_columns k ON k.constraint_object_id = f.object_id
     JOIN sys.columns c ON c.object_id = k.parent_object_id AND c.column_id = k.parent_column_id
     JOIN sys.tables rt ON rt.object_id = k.referenced_object_id JOIN sys.schemas rs ON rs.schema_id = rt.schema_id
     JOIN sys.columns rc ON rc.object_id = k.referenced_object_id AND rc.column_id = k.referenced_column_id
     WHERE f.parent_object_id = t.object_id ORDER BY f.name, k.constraint_column_id FOR JSON PATH) AS [foreignKeys]
FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id
ORDER BY s.name, t.name
FOR JSON PATH;
