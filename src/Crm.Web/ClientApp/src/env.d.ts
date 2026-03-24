/// <reference types="vite/client" />

declare module '*.vue' {
  import type { DefineComponent } from 'vue'
  const component: DefineComponent<object, object, unknown>
  export default component
}

/** 由 Razor（如 Cases/Index.cshtml）注入之執行期設定 */
export interface CrmWindowConfig {
  caseStaff?: boolean
  externalUrls?: {
    ehr?: string
    report?: string
    patientHome?: string
  }
}

declare global {
  interface Window {
    __crmConfig?: CrmWindowConfig
  }
}

export {}
