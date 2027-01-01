---
title: The MCP server goes on with a question after its input has ended
status: accepted
area: code
severity: Low
tasks: BL-061
---

Give `Item` 20,000 rows. Call `ask` with the three-way count from AF-0011, wait 1 second, and close the server's input.

- **Happened:** `scowl-mcp` was still running 60 seconds later, and I killed it.
- **Expected:** it stops the question and ends. An MCP client closes the input to shut a server down.

This is probably older than preview.7, because the old loop also finished a question before it read on. I did not run this case on preview.6. BL-044 added what is needed to fix it: at the end of the input, cancel the calls.
