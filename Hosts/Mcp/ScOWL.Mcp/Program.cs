using System.Text;
using ScOWL.Composition;
using ScOWL.Mcp;

// MCP is UTF-8 on every computer, whatever the console uses, and must not start with a byte order mark.
UTF8Encoding encoding = new(encoderShouldEmitUTF8Identifier: false);
using StreamReader input = new(Console.OpenStandardInput(), encoding);
using StreamWriter output = new(Console.OpenStandardOutput(), encoding) { AutoFlush = true, NewLine = "\n" };
return McpServer.Run(CommandCatalogue.All, args, input, output, Console.Error);
