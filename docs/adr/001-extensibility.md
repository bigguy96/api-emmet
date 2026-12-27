# 001 · In-process Visual Studio adapter

**Selected for the prototype, pending host validation.** Existing C# completion, explicit edits, settings and a solution lifetime are required. The [model comparison](../visual-studio-extensibility-comparison.md) rules out pure out-of-process IntelliSense and a second C# LSP. Choose one VSSDK AsyncPackage with editor MEF exports. Hybrid would still run in process and add a second set of APIs without a current requirement.

This simplifies registration but makes UI stalls and extension faults IDE risks. Isolate generation in the child and fail closed to explicit commands if completion composition fails. Revisit if Microsoft adds equivalent out-of-process providers, the C# host excludes our provider, or native completion leaves scope.
