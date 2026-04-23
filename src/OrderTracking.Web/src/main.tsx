// =============================================================================
// main.tsx — Ponto de entrada do bundle React (Vite).
// -----------------------------------------------------------------------------
// Monta a aplicação dentro da <div id="root"> do index.html usando a API
// createRoot do React 18+. O StrictMode ajuda a detectar efeitos colaterais
// e APIs depreciadas em desenvolvimento (ele não é executado em produção).
// =============================================================================

import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import './index.css'
import App from './App.tsx'

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App />
  </StrictMode>,
)
