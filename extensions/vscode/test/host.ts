
import { strict as assert } from 'node:assert';
import { writeFile } from 'node:fs/promises';
import { setTimeout as delay } from 'node:timers/promises';
import * as vscode from 'vscode';
import { RequestCanceled } from '../src/backend';
import { expandAt } from '../src/editor-edit';
import type { Expansion } from '../src/protocol';
import { compatibilityFixtures } from './compat-fixtures';

export async function run(): Promise<void> {
  const extension = vscode.extensions.getExtension('api-emmet.api-emmet');
  assert.ok(extension, 'API Emmet is installed in the Extension Development Host');
  const restricted = process.env.API_EMMET_TEST_RESTRICTED === '1';
  assert.equal(vscode.workspace.isTrusted, !restricted);
  await extension.activate();
  if (process.env.API_EMMET_TEST_PROFILES === '1') {
    assert.equal(vscode.workspace.workspaceFolders?.length, 2);
    const uri = vscode.Uri.joinPath(vscode.workspace.workspaceFolders![0]!.uri, 'client.cs');
    const editor = await vscode.window.showTextDocument(await vscode.workspace.openTextDocument(uri));
    const end = editor.document.lineAt(0).range.end;
    editor.selection = new vscode.Selection(end, end);
    await vscode.commands.executeCommand('apiEmmet.expandAbbreviation');
    assert.match(editor.document.getText(), /^\/\/ verified csharp-net472[\s\S]*Newtonsoft\.Json/u);
    await markPassed();
    return;
  }
  if (process.env.API_EMMET_TEST_COMPATIBILITY === '1') {
    await runCompatibility();
    await markPassed();
    return;
  }

  const commands = await vscode.commands.getCommands();
  for (const command of ['loadSpecification', 'reloadSpecifications', 'unloadSpecification', 'browseEndpoints',
    'inspectEndpoint', 'expandAbbreviation', 'selectTemplate', 'selectGenerationProfile', 'selectTemplatePack',
    'browseTemplates', 'inspectTemplate', 'validateCustomTemplates', 'reloadTemplates', 'createCustomTemplatePack',
    'previewGeneratedCode', 'restartBackend', 'showOutput', 'browseSchemas',
    'inspectSchema', 'generateDto', 'generateEndpointDtos', 'generateAllDtos', 'generateMethodWithDtos']) {
    assert.ok(commands.includes('apiEmmet.' + command), command + ' is registered');
  }

  const original = '    api:weather:GET:GetAlertSeverities:csharp-inline\n    // Keep this line';
  const document = await vscode.workspace.openTextDocument({ language: 'csharp', content: original });
  const editor = await vscode.window.showTextDocument(document);
  const cursor = document.lineAt(0).range.end;
  const beforeExpansion = document.getText();
  editor.selection = new vscode.Selection(cursor, cursor);
  if (restricted) {
    const result = await vscode.commands.executeCommand<vscode.CompletionList>(
      'vscode.executeCompletionItemProvider', document.uri, cursor, ':');
    assert.ok(!result?.items.some(item => item.command?.command === 'apiEmmet.acceptCompletion'));
    await vscode.commands.executeCommand('apiEmmet.expandAbbreviation');
    assert.equal(document.getText(), beforeExpansion);
    await markPassed();
    return;
  }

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
    await vscode.window.showTextDocument(document);
    await vscode.commands.executeCommand('undo');
    for (let retry = 0; retry < 20 && document.getText() !== beforeExpansion; retry++) {
      await delay(50);
    }
    assert.equal(document.getText(), beforeExpansion);
  }
  assert.match((await completeAt('    api:we')).join('\n'), /api:weather:/u);
  assert.match((await completeAt('    api:weather:ge')).join('\n'), /api:weather:GET:/u);
  assert.match((await completeAt('    api:weather:GET:GetAlertSever')).join('\n'), /GetAlertSeverities/u);
  assert.match((await completeAt('api:weather:dto:WeatherFore')).join('\n'), /WeatherForecast:model/u);
  assert.match((await completeAt('api:weather:GET:GetAlertSeverities:csharp-service:with')).join('\n'), /with-dtos/u);
  const dto = 'api:weather:dto:WeatherForecast:model';
  const dtoDocument = await vscode.workspace.openTextDocument({ language: 'csharp', content: dto });
  const dtoEditor = await vscode.window.showTextDocument(dtoDocument);
  dtoEditor.selection = new vscode.Selection(0, dto.length, 0, dto.length);
  await vscode.commands.executeCommand('apiEmmet.expandAbbreviation');
  assert.match(dtoDocument.getText(), /namespace ApiEmmet\.Generated;[\s\S]*class WeatherForecast/u);
  await vscode.commands.executeCommand('undo');
  for (let retry = 0; retry < 20 && dtoDocument.getText() !== dto; retry++) { await delay(50); }
  assert.equal(dtoDocument.getText(), dto);
  assert.deepEqual((await completeAt('    api:weather:GET:GetAlertSeverities:csharp-'))
    .filter(item => item.startsWith('api:')).sort(), [
    'api:weather:GET:GetAlertSeverities:csharp-inline', 'api:weather:GET:GetAlertSeverities:csharp-service'
  ]);
  const otherProvider = vscode.languages.registerCompletionItemProvider({ language: 'csharp' },
    { provideCompletionItems: () => [new vscode.CompletionItem('IndependentSymbol')] }, ':');
  try {
    const both = await completeAt('    api:weather:GET:GetAlertSever');
    assert.ok(both.includes('IndependentSymbol'));
    assert.ok(both.some(item => item.includes('GetAlertSeverities')));
    const outside = await completeAt('    ordinary');
    assert.ok(outside.includes('IndependentSymbol'));
    assert.ok(!outside.some(item => item.startsWith('api:')));
  } finally {
    otherProvider.dispose();
  }

  const tabDocument = await vscode.workspace.openTextDocument({ language: 'csharp', content: '    api:weather:GET:GetAlertSeverities:csharp-service' });
  const tabEditor = await vscode.window.showTextDocument(tabDocument);
  const tabCursor = tabDocument.lineAt(0).range.end;
  tabEditor.selection = new vscode.Selection(tabCursor, tabCursor);
  await vscode.commands.executeCommand('editor.action.triggerSuggest');
  for (let retry = 0; retry < 20 && tabDocument.getText().includes('api:weather:'); retry++) {
    await delay(150);
    await vscode.commands.executeCommand('acceptSelectedSuggestion');
  }
  assert.match(tabDocument.getText(), /^\s*public static async/u);
  assert.match(tabDocument.getText(), /"api\/alerts\/severities"/u);
  const ordinary = await vscode.workspace.openTextDocument({ language: 'csharp', content: 'Ordinary' });
  const ordinaryEditor = await vscode.window.showTextDocument(ordinary);
  const ordinaryCursor = ordinary.lineAt(0).range.end;
  ordinaryEditor.selection = new vscode.Selection(ordinaryCursor, ordinaryCursor);
  await vscode.commands.executeCommand('tab');
  assert.match(ordinary.getText(), /^Ordinary[ \t]+$/u);

  const targetDoc = await vscode.workspace.openTextDocument({ language: 'csharp', content: original });
  const range = new vscode.Range(0, 4, 0, targetDoc.lineAt(0).range.end.character);
  const abbreviation = targetDoc.getText(range);
  for (const change of [
    async () => { await vscode.window.showTextDocument(ordinary); await vscode.window.showTextDocument(targetDoc); },
    async (editor: vscode.TextEditor) => { await editor.edit(edit => edit.insert(targetDoc.lineAt(1).range.end, ' edited')); }
  ]) {
    const target = await vscode.window.showTextDocument(targetDoc);
    const selection = range.end;
    target.selection = new vscode.Selection(selection, selection);
    let finish!: (reply: Expansion) => void;
    let pendingSignal!: AbortSignal;
    const pending = expandAt(target, range, abbreviation, signal => {
      pendingSignal = signal;
      return new Promise(resolve => { finish = resolve; });
    });
    await change(target);
    assert.ok(pendingSignal.aborted);
    finish({ code: 'Incorrect destination', template: 'test',
      endpoint: { alias: 'weather', method: 'GET', path: '/test' }, diagnostics: [] });
    await assert.rejects(pending, RequestCanceled);
    assert.equal(targetDoc.getText(range), abbreviation);
    assert.ok(!ordinary.getText().includes('Incorrect destination'));
  }
  await markPassed();
}

async function completeAt(text: string): Promise<string[]> {
  const document = await vscode.workspace.openTextDocument({ language: 'csharp', content: text });
  await vscode.window.showTextDocument(document);
  const list = await vscode.commands.executeCommand<vscode.CompletionList>(
    'vscode.executeCompletionItemProvider', document.uri, document.lineAt(0).range.end, ':');
  return list?.items.map(item => typeof item.label === 'string' ? item.label : item.label.label) ?? [];
}

async function markPassed(): Promise<void> {
  const result = process.env.API_EMMET_HOST_RESULT;
  assert.ok(result);
  await writeFile(result, 'passed');
}

async function runCompatibility(): Promise<void> {
  const fixtures = await compatibilityFixtures();
  const later = fixtures.at(-1)!;
  const lateOperation = later.operations[0]!;
  const lateText = ['api', later.alias, lateOperation.method, lateOperation.id, 'csharp-inline'].join(':');
  assert.ok(!(await completeAt(lateText)).includes(lateText));

  for (const fixture of fixtures) {
    if (fixture === later) {
      await vscode.workspace.getConfiguration('apiEmmet').update('specifications',
        fixtures.map(({ alias, file }) => ({ alias, path: file })), vscode.ConfigurationTarget.Workspace);
      await vscode.commands.executeCommand('apiEmmet.reloadSpecifications');
    }
    for (const operation of fixture.operations) {
      const selector = operation.id ?? operation.path;
      const abbreviation = ['api', fixture.alias, operation.method, selector, 'csharp-inline'].join(':');
      const fragment = ['api', fixture.alias, operation.method, selector.slice(0, -1)].join(':');
      const partialMatches = await completeAt('    ' + fragment);
      const defaultAbbreviation = ['api', fixture.alias, operation.method, selector, 'csharp-service'].join(':');
      assert.ok(partialMatches.includes(defaultAbbreviation), defaultAbbreviation + ' is discovered from the specification');
      const document = await vscode.workspace.openTextDocument({
        language: 'csharp', content: '    ' + abbreviation + '\n    // Keep this line'
      });
      const editor = await vscode.window.showTextDocument(document);
      const cursor = document.lineAt(0).range.end;
      editor.selection = new vscode.Selection(cursor, cursor);
      const items = await vscode.commands.executeCommand<vscode.CompletionList>(
        'vscode.executeCompletionItemProvider', document.uri, cursor, ':');
      const match = items?.items.find(item => item.insertText === abbreviation);
      assert.ok(match, abbreviation + ' is offered for the exact operation');
      assert.ok(match.range instanceof vscode.Range);
      assert.equal(document.getText(match.range), abbreviation);
      if (!operation.supported) {
        assert.equal(match.command, undefined);
        assert.ok(match.detail?.includes(operation.diagnostic!));
        continue;
      }
      await vscode.commands.executeCommand('apiEmmet.expandAbbreviation');
      assert.match(document.getText(), /requestPath/u);
      assert.ok(!document.getText().includes('SYNTHETIC_'));
      assert.equal(document.lineAt(document.lineCount - 1).text, '    // Keep this line');
    }
  }

  const newSpec = { alias: 'transit', path: 'timetable.json' };
  await vscode.workspace.getConfiguration('apiEmmet').update('specifications',
    [...fixtures.map(({ alias, file }) => ({ alias, path: file })), newSpec], vscode.ConfigurationTarget.Workspace);
  await vscode.commands.executeCommand('apiEmmet.reloadSpecifications');
  const extensions = await completeAt('    api:transit:GET:departure_199');
  assert.ok(extensions.includes('api:transit:GET:departure_1999:csharp-service'));
}
