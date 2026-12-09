
import * as vscode from 'vscode';
import { ClientError, RequestCanceled } from './backend';
import { indentCode } from './editor-model';
import type { Expansion } from './protocol';

export async function expandAt(
  editor: vscode.TextEditor, range: vscode.Range, abbreviation: string,
  generate: (signal: AbortSignal) => PromiseLike<Expansion>
): Promise<Expansion> {
  const document = editor.document;
  const selection = editor.selection;
  const version = document.version;
  const pending = new AbortController();
  const stillCurrent = () => vscode.window.activeTextEditor === editor && !document.isClosed &&
    document.version === version && editor.selections.length === 1 && editor.selection.isEqual(selection) &&
    range.contains(selection.active) && document.getText(range) === abbreviation;

  if (!stillCurrent()) {
    throw new RequestCanceled();
  }
  const subscriptions = [
    vscode.window.onDidChangeActiveTextEditor(active => { if (active !== editor) { pending.abort(); } }),
    vscode.workspace.onDidChangeTextDocument(event => { if (event.document === document && !stillCurrent()) { pending.abort(); } }),
    vscode.window.onDidChangeTextEditorSelection(event => {
      if (event.textEditor === editor && !stillCurrent()) {
        pending.abort();
      }
    })
  ];
  let result: Expansion;
  try {
    result = await generate(pending.signal);
    if (pending.signal.aborted || !stillCurrent()) {
      throw new RequestCanceled();
    }
  } finally {
    for (const subscription of subscriptions) {
      subscription.dispose();
    }
  }
  if (result.files !== undefined) {
    if (!result.files.length) {
      return result;
    }
    const ends = [document.getText().slice(0, document.offsetAt(range.start)),
      document.getText().slice(document.offsetAt(range.end))];
    if (result.files.length !== 1 || ends.some(text => text.trim().length !== 0)) {
      throw new ClientError('Put the DTO abbreviation alone in a C# document or use a DTO command to preview or save files.');
    }
  }
  await insert(editor, range, version, result.code);
  return result;
}

export async function insert(editor: vscode.TextEditor, range: vscode.Range, version: number, code: string): Promise<void> {
  if (!vscode.workspace.isTrusted || vscode.window.activeTextEditor !== editor ||
      editor.document.version !== version || editor.document.isClosed) {
    throw new ClientError('The destination changed. Run the command again.');
  }
  const eol = editor.document.eol === vscode.EndOfLine.CRLF ? '\r\n' : '\n';
  const text = indentCode(code, editor.document.lineAt(range.start.line).text, eol);
  if (!await editor.edit(edit => edit.replace(range, text), { undoStopBefore: true, undoStopAfter: true })) {
    throw new ClientError('Could not insert the generated code in this editor.');
  }
}
