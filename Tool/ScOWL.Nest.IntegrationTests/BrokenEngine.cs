namespace ScOWL.Nest.IntegrationTests;

// PostgreSQL's image, with a server that prints a line to each stream and fails.
internal sealed class BrokenEngine(NestRepository repository, NestStorage storage, EngineDescription description) : PostgresEngine(repository, storage, description)
{
    protected override IReadOnlyList<string> ServerCommand => ["sh", "-c", "echo nest-test-printed; echo nest-test-logged >&2; exit 7"];
}
