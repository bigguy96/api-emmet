
# Install API Emmet for VS Code

See the [Windows x64 candidate guide](vscode-installation-guide.md) and [support matrix](release-support-matrix.md) for 13C.3. Use the distribution directory and a separate test profile.

Use desktop VS Code 1.96 or later. The 0.1.0 installation validated here is **Windows x64**. Choose `api-emmet-0.1.0-win32-x64.vsix` from the local build or workflow artifacts. The VSIX supplies its .NET 10 backend. Local OpenAPI processing needs neither a separate .NET installation nor an internet connection.

## Install a VSIX

- **VS Code interface** — Open Extensions and choose **Install from VSIX…** from the Extensions view menu. Select the matching VSIX and reload the window if prompted.
- **Command line** — Run the following from the repository root when using the local artifact. Adjust the file path if you downloaded it elsewhere.

~~~sh
code --install-extension artifacts/vsix/api-emmet-0.1.0-win32-x64.vsix
~~~

The extension uses Workspace Trust. In a trusted workspace, run **API Emmet: Load Specification** and select a local OpenAPI JSON or YAML file. To try SampleApi, load the repository’s `tests/ApiEmmet.UnitTests/Fixtures/SampleApi.openapi.json` as `weather`. Open a C# file and try the following.

~~~text
api:weather:GET:GetAlertSeverities:csharp-inline
api:weather:GET:GetLocationCountries:csharp-service
~~~

Choose **API Emmet: Expand Abbreviation** or select an API Emmet completion. **API Emmet: Browse Endpoints** lists operations and can preview the generated code. Use the inline template inside an async method and the service template inside a class. Other specifications use their own operation IDs and aliases.

HTTPS specification loads and reloads require explicit approval. The bundled backend rejects redirects and URLs with credentials, queries, or fragments. For a local HTTP server such as SampleApi, save its OpenAPI document and load the file.

## Uninstall

- **VS Code interface** — Find **API Emmet** in Installed Extensions, select **Uninstall**, and reload the window if prompted.
- **Command line** — Run `code --uninstall-extension api-emmet.api-emmet`. Close or reload active VS Code windows to stop their extension-host sessions.

Your specification files remain in their original location. Remove any `apiEmmet.*` settings you no longer use.

## Troubleshooting

If the backend fails to start, check that the VSIX target matches the machine running the VS Code extension host, and open **API Emmet: Show Output**. If you previously configured `apiEmmet.backendPath`, clear that User setting to use the packaged backend and run **API Emmet: Restart Backend**. The backend runs locally and restarts on demand after a failure. Generated methods may need DTO definitions and an initialized `HttpClient` in your C# project. [API compatibility report](api-compatibility-report.md)
