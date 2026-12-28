import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import App from './App.tsx';
import { startI18n } from './i18n/index.ts';
import { applyTheme, initialTheme } from './context/ThemeContext.tsx';
import './styles/tokens.css';
import './styles/base.css';
import './styles/shell.css';
import './styles/components.css';
import './styles/views.css';
import './styles/tests.css';

applyTheme(initialTheme());

void startI18n().then(() => {
  const root = document.getElementById('root');
  if (!root) throw new Error('The page has no #root element.');
  createRoot(root).render(<StrictMode><App /></StrictMode>);
});
