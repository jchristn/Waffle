import { useCallback, useState } from 'react';

/** State kept in local storage. `check` rejects a damaged or outdated value. */
export function useStored<T>(key: string, fallback: T, check: (value: unknown) => value is T): [T, (value: T) => void] {
  const [value, setValue] = useState<T>(() => {
    try {
      const parsed: unknown = JSON.parse(localStorage.getItem(key) ?? 'null');
      return check(parsed) ? parsed : fallback;
    } catch {
      return fallback;
    }
  });
  const store = useCallback((next: T) => {
    setValue(next);
    try { localStorage.setItem(key, JSON.stringify(next)); } catch { /* The choice lasts for this page. */ }
  }, [key]);
  return [value, store];
}

export function isStringList(value: unknown): value is string[] {
  return Array.isArray(value) && value.every((x) => typeof x === 'string');
}
