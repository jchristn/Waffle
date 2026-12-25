import js from '@eslint/js';
import globals from 'globals';
import hooks from 'eslint-plugin-react-hooks';
import ts from 'typescript-eslint';

const production = {
  files: ['src/**/*.{ts,tsx}'],
  plugins: { 'react-hooks': hooks },
  languageOptions: { globals: globals.browser },
  rules: {
    ...hooks.configs.recommended.rules,
    '@typescript-eslint/no-explicit-any': 'error',
    'no-restricted-globals': ['error', 'alert', 'confirm', 'prompt'],
    // Model output is shown as text only. Nothing in the dashboard may insert HTML.
    'no-restricted-syntax': [
      'error',
      { selector: "JSXAttribute[name.name='dangerouslySetInnerHTML']", message: 'Captured content is text. Never insert HTML.' },
      { selector: "MemberExpression[property.name=/^(innerHTML|outerHTML|insertAdjacentHTML)$/]", message: 'Never insert HTML.' },
      { selector: "MemberExpression[property.name=/^toLocale(Date|Time)?String$/]", message: 'Use src/i18n/formatters.ts.' },
    ],
    'no-restricted-imports': ['error', { patterns: [{ group: ['**/mock/**'], message: 'The mock API is not production code.' }] }],
  },
};

export default ts.config(
  { ignores: ['dist', 'node_modules', 'test-results', 'playwright-report', 'screenshots'] },
  js.configs.recommended,
  ...ts.configs.recommended,
  { files: ['**/*.{mjs,js}', 'mock/**/*.ts', 'tests/**/*.{ts,tsx}', '*.ts'], languageOptions: { globals: { ...globals.node, ...globals.browser } } },
  { rules: { '@typescript-eslint/no-unused-vars': ['error', { varsIgnorePattern: '^_', argsIgnorePattern: '^_', ignoreRestSiblings: true }] } },
  production,
  // Only the API client may call fetch or open a socket.
  {
    files: ['src/**/*.{ts,tsx}'], ignores: ['src/api/**'],
    rules: { 'no-restricted-globals': ['error', 'alert', 'confirm', 'prompt', 'fetch', 'WebSocket', 'XMLHttpRequest'] },
  },
);
