# 疾病認證個案管理公版（雛型）

ASP.NET Core 8 **Razor Pages** + **Vue 3**（Vite）+ **EF Core** + **SQL Server**。雛型為**單一站台、同源 `/api`**；上線拆分 Api 時請設定 `ApiBaseUrl`、CORS 與 JWT（見下方）。

## 需求

- .NET 8 SDK
- SQL Server 或 **LocalDB**（預設連線字串已指向 `(localdb)\mssqllocaldb`）
- Node.js 18+（建置 Vue 前端）

## 執行

```powershell
cd src/Crm.Web
dotnet ef database update --project ../Crm.Infrastructure
dotnet run
```

瀏覽 `https://localhost:7xxx`（埠號見終端機輸出）。開發環境 Swagger：`/swagger`。

### 前端建置（修改 Vue 後）

```powershell
cd src/Crm.Web/ClientApp
npm install
npm run build
```

產物輸出至 `wwwroot/app/`。

## 示範帳號

| 帳號 | 密碼 | 角色 |
|------|------|------|
| admin@local | Admin123! | Admin |
| cm@local | Cm123! | CaseManager（個管） |
| doc@local | Doc123! | Doctor |
| readonly@local | Read123! | ReadOnly |

## 種子資料

- 四個疾病計畫：**疼痛照護**（PAIN_CARE）、**關節置換**（JOINT_REPLACEMENT）、**創傷性腦損傷**（TBI）、**失智症**（DEMENTIA）
- 一筆示範個案（疼痛照護）與一筆訪視紀錄

## 案件列表頁（`/Cases`）前端組態

Razor 頁面 `Pages/Cases/Index.cshtml` 會注入 `window.__crmConfig`：

- `caseStaff`：是否為個管／管理員（顯示「變更收案狀態」等操作）。
- `externalUrls`：`ehr`、`report`、`patientHome` 為 URL 字串模板，可含佔位 `{chartNumber}`、`{enrollmentNumber}`、`{id}`；用於列表「收案編號」欄之 EHR／報告／病人首頁捷徑。未填則對應按鈕為 disabled。

## 環境變數與連線

- `ConnectionStrings:DefaultConnection`：在 `appsettings.json` 或環境變數 `ConnectionStrings__DefaultConnection` 覆寫。

## 上線前拆分 Api（split-deploy）

1. 將 Web API 專案獨立部署；Web 僅 Razor + 靜態檔。
2. Vue 的 `fetch` 基底改為設定之 `ApiBaseUrl`（組態注入）。
3. Api 專案啟用 **CORS**（允許 Web 來源）與 **JWT Bearer**；Cookie 登入可改為 Token 端點換發 JWT。

## 專案結構

- `src/Crm.Web` — Razor Pages、API 控制器、wwwroot
- `src/Crm.Infrastructure` — EF Core 實體、`CrmDbContext`、Migrations、種子
- `src/Crm.Application` — 可擴充應用服務
- `src/Crm.Web/ClientApp` — Vue 3 原始碼
