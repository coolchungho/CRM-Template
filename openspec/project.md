# 專案脈絡（Project context）

疾病認證個案管理**公版**：同一套程式支援多個 **`DiseaseProgram`**（疾病／計畫）。完整敘事與畫面欄位請對照 **[PRD.md](../PRD.md)** 與 **`docs/`** 截圖。

## 技術棧（Technical stack）

- **Web**：Razor Pages（.NET 8+）、Vue 3（Composition API、TypeScript）、Vite 建置至 `wwwroot`
- **API**：ASP.NET Core Web API（JSON）；API 使用 **JWT**；Web 與 Api 分離時設定 **CORS**
- **資料**：EF Core、SQL Server（`ConnectionStrings:DefaultConnection`）
- **階段**：MVP 為**單一宿主**、同源 **`/api`**；上線前改為 **Web + Api 獨立站台** 與 **`ApiBaseUrl`**。HIS 深度串接與部分通知屬 **Phase 2**（見 PRD §6）。

## 架構備註（Architecture notes）

- 列表與複雜 UI：Vue 掛載（例如 `div#crm-app`）；簡單頁面：Razor **SSR**。
- 外部捷徑：`window.__crmConfig.externalUrls`（`ehr`、`report`、`patientHome`），佔位符 `{chartNumber}`、`{enrollmentNumber}`、`{id}`；個管／管理員操作可搭配 `window.__crmConfig.caseStaff`（**CaseStaff**）。
- 計畫專用之標籤、篩選、結案／不收案原因、追蹤里程碑綁定 **`DiseaseProgram`** 與可設定 **metadata**（見 **`disease-program-configuration`** 規格）。

## 規範效力（Specification source of truth）

具有驗收效力的行為描述：**`openspec/specs/<capability>/spec.md`**。若 **PRD.md** 與規格牴觸，應透過 **`openspec/changes/`** 以 **Delta** 修正並於部署後歸檔—**勿**以「直接在 `specs/` 大改草稿」代表未來才會上的能力。
