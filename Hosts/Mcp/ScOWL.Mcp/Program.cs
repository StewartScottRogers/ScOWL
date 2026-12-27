using ScOWL.Ontology;

// An MCP server keeps standard output for protocol messages, so this goes to standard error.
// Exit code 1 tells an AI client that no server is running yet.
Console.Error.WriteLine(ProjectStatus.Message);
return 1;
