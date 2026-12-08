
const assert = require('node:assert/strict');
const { execFile, spawnSync } = require('node:child_process');
const { writeFile } = require('node:fs/promises');
const { join, relative, isAbsolute, sep } = require('node:path');
const { setTimeout: delay } = require('node:timers/promises');
const { promisify } = require('node:util');
const vscode = require('vscode');

exports.run = async () => {
  const mode = process.env.API_EMMET_INSTALL_MODE;
  const extension = vscode.extensions.getExtension('api-emmet.api-emmet');
  assert.ok(extension);
  const rel = relative(process.env.API_EMMET_INSTALL_ROOT, extension.extensionPath);
  assert.ok(rel && !isAbsolute(rel) && rel !== '..' && !rel.startsWith('..' + sep));
  assert.equal(extension.packageJSON.version, '0.1.0');
  assert.equal(vscode.workspace.isTrusted, mode === 'trusted');
  assert.equal(vscode.workspace.getConfiguration('apiEmmet').get('backendPath'), '');
  assert.equal(spawnSync('dotnet', ['--version']).error?.code, 'ENOENT');
  const backend = join(extension.extensionPath, 'backend', 'ApiEmmet.Server.exe');
  const checks = ['VSIX activation outside the repository', 'dotnet absent from PATH'];
  await extension.activate();

  const prefix = 'api:sample:GET:GetAlertSeverities:csharp-inline';
  const editor = await openAt(prefix);
  if (mode === 'restricted') {
    const suggestions = await complete(editor);
    assert.ok(!suggestions?.items.some(item => item.insertText === prefix));
    await vscode.commands.executeCommand('apiEmmet.expandAbbreviation');
    assert.equal(editor.document.lineAt(0).text, prefix);
    assert.deepEqual(await pids(backend), []);
    checks.push('Restricted Mode prevented startup and expansion');
  } else {
    const suggestions = await complete(editor);
    assert.ok(suggestions?.items.some(item => item.insertText === prefix));
    const [initialPid] = await waitFor(() => pids(backend), value => value.length === 1);
    await vscode.commands.executeCommand('apiEmmet.expandAbbreviation');
    assert.match(editor.document.getText(), /"api\/alerts\/severities"/u);
    const other = await openAt('api:archive:GET:/folders/{folderId}:csharp-service');
    const matches = await complete(other);
    assert.ok(matches?.items.some(item => item.insertText === other.document.getText().trim()));
    await vscode.commands.executeCommand('apiEmmet.expandAbbreviation');
    assert.match(other.document.getText(), /Task<FolderNode>/u);
    checks.push('bundled backend', 'SampleApi JSON and Archive YAML aliases', 'completion and both C# templates');

    const browse = vscode.commands.executeCommand('apiEmmet.inspectEndpoint');
    await waitFor(async () => {
      if (vscode.window.activeTextEditor?.document.uri.scheme === 'api-emmet-preview') {
        return true;
      }
      await vscode.commands.executeCommand('workbench.action.acceptSelectedQuickOpenItem');
      return false;
    }, Boolean);
    await browse;
    const details = JSON.parse(vscode.window.activeTextEditor.document.getText());
    assert.ok(['sample', 'archive'].includes(details.endpoint.identity.alias));
    checks.push('native QuickPick browse and inspect');

    await vscode.commands.executeCommand('apiEmmet.restartBackend');
    const [replacementPid] = await waitFor(() => pids(backend), value => value.length === 1 && value[0] !== initialPid);
    assert.notEqual(initialPid, replacementPid);
    assert.throws(() => process.kill(initialPid, 0), { code: 'ESRCH' });
    checks.push('restart replaced and cleaned up the prior process');

    const { ApiSession } = require(join(extension.extensionPath, 'out', 'src', 'session.js'));
    const { RequestCanceled } = require(join(extension.extensionPath, 'out', 'src', 'backend.js'));
    const session = new ApiSession({
      trusted: () => true, localSpecs: () => [], backendPath: () => backend, timeoutMs: () => 30000,
      cwd: vscode.workspace.workspaceFolders[0].uri.fsPath, log: () => {}, changed: () => {}
    });
    try {
      assert.deepEqual((await session.templates()).templates, ['csharp-inline', 'csharp-service']);
      checks.push('bundled template discovery');
      const url = process.env.API_EMMET_TEST_REMOTE_URL;
      if (url) {
        const source = { alias: 'remote', url };
        const localBackend = await session.ready();
        await assert.rejects(localBackend.request('api/load', source), /--allow-remote/u);
        await assert.rejects(session.load(source, async () => false), RequestCanceled);
        assert.equal((await session.request('api/list', undefined)).apis.length, 0);
        const remote = await session.load(source, async origin => origin.href === new URL(url).href);
        assert.ok(remote.api.endpointCount > 0 && remote.api.sourceKind === 'url');
        checks.push('installed HTTPS downloader with denied and approved client decisions');
      } else {
        checks.push('public HTTPS call skipped (no approved URL supplied)');
      }
    } finally {
      await session.dispose();
    }
  }
  await writeFile(process.env.API_EMMET_INSTALL_RESULT, JSON.stringify({ mode, backend, checks }));
};

async function openAt(text) {
  const document = await vscode.workspace.openTextDocument({ language: 'csharp', content: text + '\n' });
  const editor = await vscode.window.showTextDocument(document);
  const end = document.lineAt(0).range.end;
  editor.selection = new vscode.Selection(end, end);
  return editor;
}

async function complete(editor) {
  return vscode.commands.executeCommand('vscode.executeCompletionItemProvider',
    editor.document.uri, editor.selection.active, ':');
}

async function pids(backend) {
  const { stdout } = await promisify(execFile)(process.env.API_EMMET_INSTALL_POWERSHELL,
    ['-NoProfile', '-Command', process.env.API_EMMET_INSTALL_PID_QUERY],
    { env: { ...process.env, API_EMMET_INSTALLED_BACKEND: backend }, windowsHide: true });
  return stdout.trim().split(/\s+/u).filter(Boolean).map(Number);
}

async function waitFor(read, accepts) {
  for (let i = 0; i < 20; i++) {
    const value = await read();
    if (accepts(value)) {
      return value;
    }
    await delay(200);
  }
  throw new Error('Expected VS Code or backend state did not appear.');
}
