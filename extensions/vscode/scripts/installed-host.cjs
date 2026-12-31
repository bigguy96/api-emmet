
const assert = require('node:assert/strict');
const { execFile, spawnSync } = require('node:child_process');
const { mkdir, mkdtemp, readFile, readdir, rename, writeFile } = require('node:fs/promises');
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
    await vscode.commands.executeCommand('apiEmmet.generateDto');
    assert.equal(editor.document.lineAt(0).text, prefix);
    assert.deepEqual(await pids(backend), []);
    checks.push('Restricted Mode prevented startup, expansion, and DTO generation');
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

    const dtoText = 'api:archive:dto:FolderNode:model';
    const dto = await openAt(dtoText);
    assert.ok((await complete(dto))?.items.some(item => item.insertText === dtoText));
    await vscode.commands.executeCommand('apiEmmet.expandAbbreviation');
    assert.match(dto.document.getText(), /class FolderNode/u);
    assert.match(dto.document.getText(), /class FolderMetadata/u);
    const combined = await openAt('api:archive:GET:ListFolderRoots:csharp-service:with-dtos');
    await vscode.commands.executeCommand('apiEmmet.expandAbbreviation');
    assert.match(combined.document.getText(), /class ApiClient[\s\S]*class FolderNode/u);
    checks.push('installed schema completion, recursive DTO and combined method output');

    const configuration = vscode.workspace.getConfiguration('apiEmmet');
    await configuration.update('generationProfile', 'csharp-net472', vscode.ConfigurationTarget.Workspace);
    try {
      const legacy = await openAt('api:archive:GET:ListFolderRoots:csharp-service:with-dtos');
      await vscode.commands.executeCommand('apiEmmet.expandAbbreviation');
      assert.match(legacy.document.getText(), /Newtonsoft\.Json/u);
      assert.doesNotMatch(legacy.document.getText(), /#nullable|using var/u);
      checks.push('workspace-selected legacy profile and combined DTO expansion');
    } finally {
      await configuration.update('generationProfile', undefined, vscode.ConfigurationTarget.Workspace);
    }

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

    const schemaBrowse = vscode.commands.executeCommand('apiEmmet.browseSchemas');
    await waitFor(async () => {
      try {
        if (JSON.parse(vscode.window.activeTextEditor.document.getText()).schema) { return true; }
      } catch {
        // The current editor can still be showing the previously opened detail view.
      }
      await vscode.commands.executeCommand('workbench.action.acceptSelectedQuickOpenItem');
      return false;
    }, Boolean);
    await schemaBrowse;
    assert.ok(JSON.parse(vscode.window.activeTextEditor.document.getText()).schema.name);
    checks.push('native searchable schema picker and schema detail preview');

    const generate = vscode.commands.executeCommand('apiEmmet.generateAllDtos');
    await waitFor(async () => {
      if (vscode.window.activeTextEditor?.document.uri.path.includes('/ApiDtos-')) { return true; }
      await vscode.commands.executeCommand('workbench.action.acceptSelectedQuickOpenItem');
      return false;
    }, Boolean);
    assert.match(vscode.window.activeTextEditor.document.getText(), /namespace ApiEmmet\.Generated;/u);
    await waitFor(async () => {
      await vscode.commands.executeCommand('workbench.action.closeQuickOpen');
      return Promise.race([generate.then(() => true), delay(100, false)]);
    }, Boolean);
    checks.push('native DTO generation and code preview');

    await vscode.commands.executeCommand('apiEmmet.restartBackend');
    const [replacementPid] = await waitFor(() => pids(backend), value => value.length === 1 && value[0] !== initialPid);
    assert.notEqual(initialPid, replacementPid);
    assert.throws(() => process.kill(initialPid, 0), { code: 'ESRCH' });
    checks.push('restart replaced and cleaned up the prior process');

    // The launcher creates a unique extensions directory and queries only this exact executable.
    assert.deepEqual(await pids(backend), [replacementPid]);
    process.kill(replacementPid);
    await waitFor(() => pids(backend), value => value.length === 0);
    const recovered = await openAt(prefix);
    assert.ok((await complete(recovered))?.items.some(item => item.insertText === prefix));
    await waitFor(() => pids(backend), value => value.length === 1 && value[0] !== replacementPid);
    checks.push('completion reconnected after a bundled backend crash');

    const { ApiSession } = require(join(extension.extensionPath, 'out', 'src', 'session.js'));
    const { RequestCanceled } = require(join(extension.extensionPath, 'out', 'src', 'backend.js'));
    const { pickGenerationOptions } = require(join(extension.extensionPath, 'out', 'src', 'generation.js'));
    const session = new ApiSession({
      trusted: () => true, localSpecs: () => [], backendPath: () => backend, timeoutMs: () => 30000,
      cwd: vscode.workspace.workspaceFolders[0].uri.fsPath, log: () => {}, changed: () => {}
    });
    try {
      assert.deepEqual((await session.templates()).templates, ['csharp-inline', 'csharp-service']);
      checks.push('bundled template discovery');
      const inlinePath = join(vscode.workspace.workspaceFolders[0].uri.fsPath, 'inline-model.json');
      await writeFile(inlinePath, JSON.stringify({
        openapi: '3.0.3', info: { title: 'Inventory', version: '1' },
        paths: { '/inventory': { get: { operationId: 'GetInventory', responses: {
          200: { description: 'Stock', content: { 'application/json': {
            schema: { type: 'object', properties: { count: { type: 'integer' } } }
          } } }
        } } } }
      }));
      await session.load({ alias: 'inline', path: inlinePath }, async () => false);
      const inline = await session.request('schema/generateAll', { alias: 'inline' });
      assert.match(inline.files[0]?.code ?? '', /class GetInventoryResponse_/u);
      checks.push('bundled generate-all mode discovers anonymous endpoint DTOs');
      const { saveGeneratedFiles } = require(join(extension.extensionPath, 'out', 'src', 'dto-files.js'));
      const folder = await mkdtemp(join(vscode.workspace.workspaceFolders[0].uri.fsPath, 'review-'));
      const trusted = () => vscode.workspace.isTrusted;
      const files = inline.files;
      const path = join(folder, files[0].fileName);
      assert.equal(await saveGeneratedFiles(folder, files, async () => assert.fail('Unexpected conflict'), trusted), true);
      assert.equal(await readFile(path, 'utf8'), files[0].code);
      await writeFile(path, 'keep');
      assert.equal(await saveGeneratedFiles(folder, files, async names => {
        assert.ok(names.includes(files[0].fileName));
        return false;
      }, trusted), false);
      assert.equal(await readFile(path, 'utf8'), 'keep');
      assert.equal(await saveGeneratedFiles(folder, files, async () => true, trusted), true);
      assert.equal(await readFile(path, 'utf8'), files[0].code);
      await assert.rejects(saveGeneratedFiles(folder, files, async () => {
        await rename(folder, folder + '-original');
        await mkdir(folder);
        return true;
      }, trusted), /directory or workspace trust changed/u);
      assert.deepEqual(await readdir(folder), []);
      checks.push('bundled DTO writer, conflict decisions and directory substitution rejection');
      await session.load({ alias: 'registry', path: join(vscode.workspace.workspaceFolders[0].uri.fsPath,
        'authentication.yaml') }, async () => false);
      const auth = await session.request('endpoint/inspect', { alias: 'registry', method: 'POST', operationId: 'Publish' });
      assert.equal(session.authenticationGeneration, true);
      const options = pickGenerationOptions(auth);
      await selectQuickPick(1);
      await selectQuickPick(2);
      await selectQuickPick(0);
      const generationOptions = await Promise.race([options, delay(8000, null, { ref: false })]);
      assert.deepEqual(generationOptions, {
        includeOptionalHeaders: false, authentication: 'credentialProvider', authenticationAlternative: 0
      });
      const authenticated = await session.request('abbreviation/expand', {
        abbreviation: 'api:registry:POST:Publish:csharp-service', includeDtos: true, generationOptions
      });
      assert.match(authenticated.code, /AllowAutoRedirect = false/u);
      assert.match(authenticated.code, /x-correlation-id/u);
      assert.match(authenticated.code, /binary content for a JSON response/u);
      assert.doesNotMatch(authenticated.code, /X-Trace|SYNTHETIC_/u);
      checks.push('native header and authentication strategy and alternative pickers with bundled DTO generation');
      await session.load({ alias: 'transfers', path: join(vscode.workspace.workspaceFolders[0].uri.fsPath,
        'transfers.json') }, async () => false);
      const transfer = await session.request('endpoint/inspect',
        { alias: 'transfers', method: 'GET', operationId: 'DownloadAlternative' });
      assert.equal(transfer.endpoint.download, true);
      const choices = pickGenerationOptions(transfer);
      await selectQuickPick(1);
      await selectQuickPick(1);
      await selectQuickPick(0);
      const transferOptions = await Promise.race([choices, delay(8000, null, { ref: false })]);
      assert.equal(transferOptions?.responseMediaType, 'application/pdf');
      assert.equal(transferOptions?.downloadStrategy, 'owned');
      const download = await session.request('abbreviation/expand', {
        abbreviation: 'api:transfers:GET:DownloadAlternative:csharp-service', generationOptions: transferOptions
      });
      assert.match(download.code, /ReadAsStreamAsync/u);
      assert.equal(download.supportFiles[0].fileName, 'ApiEmmetTransferSupport.cs');
      checks.push('native media-type, download-strategy and metadata pickers with bundled transfer support');
      const rejectedMedia = join(vscode.workspace.workspaceFolders[0].uri.fsPath, 'rejected-media.json');
      await writeFile(rejectedMedia, JSON.stringify({
        openapi: '3.1.0', info: { title: 'Transfer safety', version: '1' }, paths: {
          '/restricted': { get: { operationId: 'ReadRestricted', responses: {
            200: { description: 'Transfer', content: { 'application/pdf; token=SYNTHETIC_MEDIA_SECRET': {} } }
          } } }
        }
      }));
      await session.load({ alias: 'rejected', path: rejectedMedia }, async () => false);
      const restricted = await session.request('endpoint/inspect', { alias: 'rejected', method: 'GET', operationId: 'ReadRestricted' });
      assert.equal(restricted.endpoint.generation.supported, false);
      assert.doesNotMatch(JSON.stringify(restricted), /SYNTHETIC_MEDIA_SECRET/u);
      checks.push('bundled media diagnostics mask credential parameters');
      const url = process.env.API_EMMET_TEST_REMOTE_URL;
      if (url) {
        const source = { alias: 'remote', url };
        const localBackend = await session.ready();
        const beforeDenial = await session.request('api/list', undefined);
        assert.ok(beforeDenial.apis.length > 0 && beforeDenial.apis.every(api => api.alias !== source.alias));
        await assert.rejects(localBackend.request('api/load', source), /--allow-remote/u);
        await assert.rejects(session.load(source, async () => false), RequestCanceled);
        assert.deepEqual(await session.request('api/list', undefined), beforeDenial);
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

async function selectQuickPick(index) {
  await delay(500);
  for (let step = 0; step < index; step++) {
    await vscode.commands.executeCommand('workbench.action.quickOpenSelectNext');
  }
  await vscode.commands.executeCommand('workbench.action.acceptSelectedQuickOpenItem');
}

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
