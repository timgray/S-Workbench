# C# programming style

This project is meant to be maintained by programmers, not just by the person who originally wrote it. If a programmer has to spend ten minutes figuring out what a single line of code is doing, that line probably needs to be rewritten.

## Code

- Use descriptive class, method, event and variable names. Use PascalCase for members and camelCase for local variables and parameters.
- Prefer explicit types where they make the code easier to understand. Use the normal C# language features that solve the problem, not a newer feature just because it exists.
- Keep the control flow obvious. Use normal loops and if/else blocks when they are easier to follow than LINQ, compound expressions or nested ternaries.
- Prefer named event handlers and methods. Small callbacks are fine when their purpose is obvious, such as changing the brush supplied by AvalonEdit.
- Regex is useful for recognizing compiler diagnostics and directives. Explain what the expression is looking for and what its captures mean. Do not use it to make simple string operations harder to read.
- Give meaningful names to constants, particularly protocol values, timing and layout limits.

## Organization

- Keep each class and file focused on one responsibility.
- The main window is split by feature into partial class files. The actual compiler, file handling, help process, and syntax analysis belong in their own classes.
- Keep state with the class that owns it. Only update WPF controls on the UI thread. Do not wait for an external help window to close.

## Comments and errors

- Document public classes and methods with XML summaries. Explain why a method exists, how its caller uses it, and any important assumptions or limitations.
- Comment the things a programmer would not know just by reading the line, especially timing, thread ownership, external tool behavior, and file formats. Do not comment every assignment just to have comments.
- Never silently swallow an exception. Give the programmer a useful diagnostic. The diagnostic logger cannot log its own failures, so it uses tracing as the fallback.
- Use plain ASCII in comments and documentation.
- Aim for zero compiler warnings. A source review is not a replacement for a local build and runtime test.
