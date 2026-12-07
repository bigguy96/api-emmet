
import { strict as assert } from 'node:assert';
import { writeFile } from 'node:fs/promises';
import * as vscode from 'vscode';

export async function run(): Promise<void> {
  const extension = vscode.extensions.getExtension('api-emmet.api-emmet');
  assert.ok(extension, 'API Emmet is installed in the Extension Development Host');
  assert.equal(vscode.workspace.isTrusted, true);
  await extension.activate();

  const commands = await vscode.commands.getCommands();
  for (const command of ['loadSpecification', 'reloadSpecifications', 'unloadSpecification', 'browseEndpoints',
    'inspectEndpoint', 'expandAbbreviation', 'selectTemplate', 'restartBackend', 'showOutput']) {
    assert.ok(commands.includes('apiEmmet.' + command), command + ' is registered');
  }

  const original = '    api:weather:GET:GetAlertSeverities:csharp-inline\n    // Keep this line';
  const document = await vscode.workspace.openTextDocument({ language: 'csharp', content: original });
  const editor = await vscode.window.showTextDocument(document);
  const cursor = document.lineAt(0).range.end;
  const beforeExpansion = document.getText();
  editor.selection = new vscode.Selection(cursor, cursor);

  const suggestions = await vscode.commands.executeCommand<vscode.CompletionList>(
    'vscode.executeCompletionItemProvider', document.uri, cursor, ':', 5
  );
  const suggestion = suggestions?.items.find(item => item.insertText === 'api:weather:GET:GetAlertSeverities:csharp-inline');
  assert.ok(suggestion, 'SampleApi abbreviation is suggested');
  assert.match(suggestion.detail ?? '', /GET \/api\/alerts\/severities/u);
  assert.equal(suggestion.command?.command, 'apiEmmet.acceptCompletion');
  assert.ok(suggestion.range instanceof vscode.Range);
  assert.equal(document.getText(suggestion.range), original.split('\n')[0]?.trim());

  for (const [command, args] of [
    [suggestion.command.command, suggestion.command.arguments ?? []],
    ['apiEmmet.expandAbbreviation', []]
  ] as const) {
    await vscode.commands.executeCommand(command, ...args);
    assert.match(document.getText(), /^ {4}var requestPath/u);
    assert.match(document.getText(), /"api\/alerts\/severities"/u);
    assert.equal(document.lineAt(document.lineCount - 1).text, '    // Keep this line');
    await vscode.commands.executeCommand('undo');
    assert.equal(document.getText(), beforeExpansion);
  }
  const result = process.env.API_EMMET_HOST_RESULT;
  assert.ok(result);
  await writeFile(result, 'passed');
}
