# API Emmet — Development Instructions

## Project objective

Create an Emmet-inspired developer productivity tool that generates source code from OpenAPI specifications using abbreviations and customizable templates.

## Technology stack

- .NET 10
- C#
- Microsoft.OpenApi
- Scriban
- xUnit
- Roslyn for generated C# validation
- TypeScript for the future VS Code extension
- C# for the future Visual Studio extension

## Architecture principles

- Keep the core generation engine independent of any IDE.
- Separate OpenAPI parsing, endpoint resolution, abbreviation parsing and code generation.
- Use dependency injection where appropriate.
- Prefer composition over inheritance.
- Use asynchronous operations for I/O.
- Support cancellation tokens where appropriate.
- Enable nullable reference types.
- Avoid unnecessary external dependencies.
- Store code generation templates in external files.
- Do not require AI or cloud services for code generation.

## Code generation requirements

- Support OpenAPI JSON and YAML.
- Support local files and remote specification URLs.
- Support path, query and header parameters.
- Support request bodies and response schemas.
- Support multiple HTTP methods.
- Support authentication metadata without embedding credentials.
- Support customizable generation templates.
- Initially target C# and .NET 10.
- Allow additional languages and frameworks in the future.

## Testing requirements

- Add unit tests for each implemented component.
- Use the SampleApi project for integration testing.
- Validate generated C# code using Roslyn.
- Test invalid inputs and unsupported scenarios.
- Run dotnet build and dotnet test after each implementation phase.

## Development workflow

- Inspect the existing solution before making changes.
- Implement one feature at a time.
- Do not modify unrelated projects.
- Do not introduce breaking changes without explaining them.
- Do not automatically commit or push changes.
- Summarize modified files, architectural decisions and outstanding issues.
- Do not add credentials or sensitive information to source control.
