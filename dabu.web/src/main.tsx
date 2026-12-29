import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { BrowserRouter } from 'react-router';
import '@fontsource/dm-mono/400.css';
import '@fontsource/dm-mono/500.css';
import '@fontsource-variable/dm-sans/opsz.css';
import '@fontsource-variable/fraunces/opsz.css';
import './styles.css';
import { App } from './App';
import { registerServiceWorker } from './serviceWorker';

createRoot(document.getElementById('root') as HTMLElement).render(
  <StrictMode>
    <BrowserRouter>
      <App />
    </BrowserRouter>
  </StrictMode>,
);

if (import.meta.env.PROD) {
  registerServiceWorker();
}
