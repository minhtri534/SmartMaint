import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { App } from '@/app/App'
// Self-hosted fonts (no request to Google at runtime): Be Vietnam Pro for everything (full Vietnamese), Plex Mono for codes only.
import '@fontsource/be-vietnam-pro/400.css'
import '@fontsource/be-vietnam-pro/500.css'
import '@fontsource/be-vietnam-pro/600.css'
import '@fontsource/be-vietnam-pro/700.css'
import '@fontsource/ibm-plex-mono/400.css'
import '@/index.css'
import { wakeHost } from '@/lib/host-wake'
import { initZodMessages } from '@/lib/zod-messages'
import { initTheme } from '@/shared/theme/theme'

wakeHost()
initTheme()
initZodMessages()

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App />
  </StrictMode>,
)
