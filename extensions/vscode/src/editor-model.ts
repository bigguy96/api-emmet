
import type { Call, Endpoint, TemplateList } from './protocol';

export interface AbbreviationSpan {
  start: number;
  end: number;
  text: string;
}

export function abbreviationAt(line: string, column: number): AbbreviationSpan | undefined {
  const tokens = line.matchAll(/(?<![\p{ID_Continue}.:/-])api:(?:%[0-9a-f]{2}|[^\s;,"'\x60()[\]=<>+*%&|!?~^])*/giu);
  for (const match of tokens) {
    const start = match.index;
    let text = match[0];
    // A closing brace outside an OpenAPI route can belong to the surrounding C#.
    while (text.endsWith('}') && text.split('}').length > text.split('{').length) {
      text = text.slice(0, -1);
    }
    const end = start + text.length;
    if (start + 4 <= column && column <= end) {
      return { start, end, text };
    }
  }
  return undefined;
}

export function indentCode(code: string, line: string, eol: string): string {
  const indent = /^\s*/u.exec(line)?.[0] ?? '';
  return code.replace(/\r?\n$/u, '').split(/\r?\n/u)
    .map((text, index) => index > 0 && text.length > 0 ? indent + text : text).join(eol);
}

export interface Completion {
  text: string;
  endpoint?: Endpoint;
  finish?: boolean;
  description?: string;
}

// These labels guide input before the backend can resolve a selector.
const methods = ['GET', 'POST', 'PUT', 'PATCH', 'DELETE', 'HEAD', 'OPTIONS', 'TRACE', 'CONNECT', 'QUERY'];
const begins = (value: string, prefix: string) => value.toLowerCase().startsWith(prefix.toLowerCase());

export async function completions(
  typed: string, aliases: readonly string[], catalog: TemplateList, selectedTemplate: string | undefined,
  call: Call, signal?: AbortSignal, dtoGeneration = true
): Promise<Completion[]> {
  const [, first = '', ...rest] = typed.split(':');
  if (rest.length === 0) {
    return [...new Set([...aliases, ...methods])].filter(value => begins(value, first))
      .map(value => ({ text: 'api:' + value + ':' }));
  }
  const alias = aliases.find(value => value.toLowerCase() === first.toLowerCase());
  const method = methods.find(value => value === first.toUpperCase());
  const results = new Map<string, Completion>();
  if (alias && rest.length === 1) {
    for (const candidate of methods.filter(value => begins(value, rest[0]!))) {
      const text = 'api:' + alias + ':' + candidate + ':';
      results.set(text, { text });
    }
    if (dtoGeneration && begins('dto', rest[0]!)) {
      const text = 'api:' + alias + ':dto:';
      results.set(text, { text });
    }
  }
  if (dtoGeneration && alias && rest[0]?.toLowerCase() === 'dto' && rest.length >= 2 && rest.length <= 3 &&
      (rest[2] === undefined || begins('model', rest[2]))) {
    let query = rest[1]!;
    try {
      query = decodeURIComponent(query);
    } catch {
      return [];
    }
    const { schemas } = await call('schema/search', { alias, query, limit: 20 }, signal);
    for (const schema of schemas) {
      const encoded = encodeURIComponent(schema.name).replace(/[!'()*~]/gu, char =>
        '%' + char.charCodeAt(0).toString(16).toUpperCase());
      const text = ['api', alias, 'dto', encoded, 'model'].join(':');
      results.set(text, { text, description: schema.description ?? schema.types.join(', '), finish: true });
    }
  }
  if (dtoGeneration && alias && rest.length === 4 && rest[2] === 'csharp-service' && begins('with-dtos', rest[3]!)) {
    const { suggestions } = await call('abbreviation/suggest', {
      alias, method: rest[0], query: rest[1], template: rest[2], limit: 20
    }, signal);
    return suggestions.filter(({ endpoint }) => [endpoint.identity.operationId, endpoint.identity.path]
      .some(selector => selector?.toLowerCase() === rest[1]!.toLowerCase()))
      .map(({ abbreviation, endpoint }) => ({
        text: abbreviation + ':with-dtos', endpoint, finish: endpoint.generation.supported
      }));
  }
  const preferred = selectedTemplate && catalog.templates.includes(selectedTemplate)
    ? selectedTemplate : catalog.defaultTemplate;
  const branches: { alias?: string; method: string; query: string; templatePrefix?: string }[] = [];
  if (method && rest.length <= 2) {
    branches.push({ method, query: rest[0]!, templatePrefix: rest[1] });
  }
  if (alias && rest.length >= 2 && rest.length <= 3 && methods.includes(rest[0]!.toUpperCase())) {
    branches.push({ alias, method: rest[0]!.toUpperCase(), query: rest[1]!, templatePrefix: rest[2] });
  }
  for (const branch of branches) {
    const { templatePrefix, ...filter } = branch;
    const templates = templatePrefix === undefined ? [preferred]
      : catalog.templates.filter(template => begins(template, templatePrefix));
    if (!templates.length) {
      continue;
    }
    const { suggestions } = await call('abbreviation/suggest', { ...filter, template: templates[0], limit: 20 }, signal);
    for (const { abbreviation, endpoint } of suggestions) {
      if (templatePrefix !== undefined &&
          ![endpoint.identity.operationId, endpoint.identity.path]
            .some(selector => selector?.toLowerCase() === filter.query.toLowerCase())) {
        continue;
      }
      const prefix = abbreviation.slice(0, abbreviation.lastIndexOf(':') + 1);
      for (const template of templates) {
        const text = prefix + template;
        results.set(text, { text, endpoint, finish: endpoint.generation.supported });
      }
    }
  }
  return [...results.values()];
}

export function endpointAbbreviation(endpoint: Endpoint, template: string): string {
  const { alias, method, path, operationId } = endpoint.identity;
  return ['api', alias, method, path.includes(':') ? operationId ?? path : path, template].join(':');
}
