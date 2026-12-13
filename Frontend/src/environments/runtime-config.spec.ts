import { afterEach, describe, expect, it } from 'vitest';

import { runtimeApiUrl } from './runtime-config';

type ConfigGlobal = Record<string, unknown>;

describe('runtimeApiUrl', () => {
  afterEach(() => {
    delete (globalThis as unknown as ConfigGlobal)['__POCKETADVISOR_CONFIG__'];
  });

  it('returns the API URL that config.js set', () => {
    (globalThis as unknown as ConfigGlobal)['__POCKETADVISOR_CONFIG__'] = {
      apiUrl: 'http://localhost:5179/api',
    };

    expect(runtimeApiUrl()).toBe('http://localhost:5179/api');
  });

  it('returns undefined when config.js was not loaded', () => {
    expect(runtimeApiUrl()).toBeUndefined();
  });

  it('returns undefined when the API URL is empty or not a string', () => {
    (globalThis as unknown as ConfigGlobal)['__POCKETADVISOR_CONFIG__'] = { apiUrl: '' };
    expect(runtimeApiUrl()).toBeUndefined();

    (globalThis as unknown as ConfigGlobal)['__POCKETADVISOR_CONFIG__'] = { apiUrl: 42 };
    expect(runtimeApiUrl()).toBeUndefined();
  });
});
