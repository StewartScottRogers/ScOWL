// Shared by every .UnitTests project. Unit tests keep no shared state, so they run in parallel.
[assembly: Parallelize(Workers = 0, Scope = ExecutionScope.MethodLevel)]
