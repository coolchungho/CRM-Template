# 產品需求文件（PRD）— 疾病認證個案管理公版

**版本**：2.0（對應細部規劃 v2）  
**摘要**：在單一程式公版上支援多種「OO疾病」認證／追蹤計畫，涵蓋收案狀態、個管紀錄、病程與訪視、追蹤列表與里程碑；管理者可設定各病專屬原因選項與追蹤窗，無需分支程式碼。雛型種子含四計畫：**疼痛照護、關節置換、創傷性腦損傷、失智症**，且各計畫皆有多筆不同狀態之測試個案。

**實作策略**：**先合後分** — 開發／PoC 階段 **單一宿主、同源 `/api`**；上線前再切 **Web + Api 獨立站台**（CORS + JWT + `ApiBaseUrl`）。技術為 **Razor Pages**、**Vue 3（TypeScript）**、**EF Core + SQL Server**。HIS／通知深度串接列 Phase 2。

**OpenSpec**：可驗收的行為需求以 **`openspec/specs/<capability>/spec.md`** 為準（SHALL／MUST、GIVEN／WHEN／THEN）；專案脈絡見 **`openspec/project.md`**。本 PRD 仍供敘事、欄位與 **`docs`** 截圖對照。若敘述與 OpenSpec 衝突，應以 **`openspec/changes/`** 提案（Delta）更新規格並歸檔後，同步修訂本文件。

---

## 1. 目標、現況痛點與設計原則

### 1.1 目標

在單一程式公版上支援多種「OO疾病」認證／追蹤計畫，涵蓋收案狀態、個管紀錄、病程與訪視、追蹤列表與里程碑；管理者可設定各病專屬原因選項與追蹤窗。

### 1.2 現況痛點（來自參考圖）

EHR 僅以「個」顯示個案摘要時，**醫師與其他職類無法看到個管師訪視細項**。新系統須讓訪視內容在權限允許下**對臨床可見**（至少唯讀），並與個案狀態一併追溯。

### 1.3 設計原則

- **OO 參數化**：標題、案件類別標籤、篩選與里程碑皆綁定 `DiseaseProgram`。
- **唯讀 vs 可編**：病人主檔與就醫清單以「自 EMR 帶入／同步」為目標；MVP 可手動或匯入；訪視支援**編輯**與**唯讀檢視**兩種模式。
- **可設定字典**：結案原因、不收案原因、追蹤節點（出院前／30 日／90 日等）依計畫設定，符合「需客製化」「依各疾病別管案條件決定」之註記。

### 1.4 雛型預設四種疾病計畫（種子資料與示範 UI）

| 顯示名稱     | 建議代碼 `Code`     |
| ------------ | ------------------- |
| **疼痛照護** | `PAIN_CARE`         |
| **關節置換** | `JOINT_REPLACEMENT` |
| **創傷性腦損傷** | `TBI`            |
| **失智症**   | `DEMENTIA`          |

列表篩選「案件類別」、個管彈窗標題「編輯 **{計畫名稱}** 個管紀錄」、多疾病入口等，皆應能載入上述四計畫之一；後續若院方新增計畫，仍透過後台設定，無需改程式核心。

---

## 2. 參考介面來源（本倉庫 `docs`）

以下檔名作為 UI／欄位規格參考（實作時對照欄位與互動）：

| 檔案 | 重點 |
| ---- | ---- |
| `docs/螢幕擷取畫面 2026-03-23 084321.png` | 個管紀錄彈窗：收案編號、病人資訊區、分頁、指標統計／追蹤、案件狀態、儲存 |
| `docs/螢幕擷取畫面 2026-03-23 084357.png` | 同上＋說明：電話回寫病人主檔、其他備註 |
| `docs/螢幕擷取畫面 2026-03-23 084427.png` | **收集狀態**：四狀態下拉、收案／結案／不收案條件欄、原因可客製、稽核自動預帶 |
| `docs/螢幕擷取畫面 2026-03-23 084457.png` | **病程紀錄**分頁：就醫日起迄、就醫清單表格、新增訪視紀錄 |
| `docs/螢幕擷取畫面 2026-03-23 084530.png` | **訪視紀錄**編輯：療程、時序、下次追蹤、訪視對象、評估表單（依院方表單帶入） |
| `docs/螢幕擷取畫面 2026-03-23 084558.png` | **病人列表**（追蹤紀錄）：篩選、子頁籤、快捷圖示、追蹤註記；急診入院通知為 Phase 2 |
| `docs/螢幕擷取畫面 2026-03-23 084626.png` | **追蹤計畫**：出院天數區間、30／90 日欄、待追蹤、照護備註 |
| `docs/螢幕擷取畫面 2026-03-23 084720.png` | **現況痛點**：「個」僅文字、訪視細項他職類看不到 |
| `docs/螢幕擷取畫面 2026-03-23 084758.png` | **個案管理狀態列表**：多疾病按鈕、其他個管表格 |
| `docs/螢幕擷取畫面 2026-03-23 084828.png` | **唯讀訪視紀錄**：主訴結構化列表範例 |

---

## 3. 功能模組對照（泳道與模組 A–D）

### 3.1 列表／追蹤（模組 A）

**OO疾病 追蹤紀錄病人列表** — **第一列**：案件類別、（非「個案管理」時）狀態；**追蹤紀錄**子頁籤另有一列**進階篩選**（見下）。四子頁籤：**追蹤紀錄｜個案管理｜門診紀錄｜追蹤計畫**。

**表格**：

- **收案編號**欄下方顯示 **EHR／報告／病人首頁** 捷徑按鈕（未設定 URL 時為 disabled，提示於 `Index.cshtml` 設定 `externalUrls`）。
- **案件類別**欄以 **Badge** 依 `DiseaseProgram.Code` 著色（與種子一致：`PAIN_CARE` 主色、`JOINT_REPLACEMENT` 成功色、`TBI` 資訊色、`DEMENTIA` 警告色；其餘次要色；UI 使用 Bootstrap 5.1 之 `bg-*`，勿用 `text-bg-*`）。

#### 3.1.1 追蹤紀錄子頁籤：篩選條件

僅在 **「追蹤紀錄」** 分頁套用並呼叫 API。第一列篩選：案件類別；**「追蹤紀錄」**時第一列為 **回覆狀態**（`intakeReplyStatus`，對應收集／回覆流程）；**門診紀錄／追蹤計畫**等其餘子頁籤第一列為 **個案狀態**（`status`，`CaseStatus` 四態）。

| 篩選欄位 | 說明 |
| -------- | ---- |
| 病歷號 | 部分比對（`chartNumber`） |
| 姓名 | 部分比對（`patientName`） |
| 回覆狀態 | 僅 **追蹤紀錄** 分頁：`IntakeReplyStatus`（`intakeReplyStatus`） |
| 個案狀態 | **非**追蹤紀錄之子頁籤：`CaseStatus`（`status`）：待收案／收案／結案／不收案 |
| 住院起日、住院迄日 | 依 `EncounterReference` 中 **來源為「住院」** 之紀錄，以 **就診日 `VisitedAt`** 落於區間內篩選（`admissionDateFrom`／`admissionDateTo`） |
| 門診日起、門診日迄 | 依 **來源為「門診」** 之紀錄，以 `VisitedAt` 落於區間內篩選（`outpatientDateFrom`／`outpatientDateTo`） |

**後端列表**（`GET /api/cases`）：若 `enrolledOnly=true` 僅列收案；否則 **有** `intakeReplyStatus` 時依回覆狀態過濾，**否則**若有 `status` 則依個案狀態過濾（兩參數不併用於同一請求之前端慣例）。

**刻意不提供**：以**回覆備註**文字做列表 API 篩選（`intakeReplyNote` 關鍵字）；個案仍可於詳情／彈窗檢視與編輯 `IntakeReplyNote` 欄位。

若同時設定住院與門診條件，後端為 **AND**（須同時滿足兩類就醫紀錄）。無對應就醫紀錄之個案不會被日期篩選命中。可提供 **清除篩選** 重設上述進階欄位。

#### 3.1.2 臨床符合條件 vs 專案收案條件

收案條件分兩類，皆存於 `DiseaseProgram.Metadata`（JSON）：

| 鍵名 | 意義 |
| ---- | ---- |
| `clinicalCriteria` | **臨床符合條件**（診斷、術式、照護需求等臨床面） |
| `programCriteria` | **專案收案條件**（認證計畫、收案期間、表單與指標、同意個管追蹤等行政／流程面） |

- **舊版**僅有 `intakeCriteria` 時，前端與種子遷移視為 **臨床符合條件**；種子啟動時若偵測舊結構可改寫為雙欄位。
- **追蹤紀錄 UI**：**臨床符合條件**固定顯示（依案件類別：全部則分計畫列出）；**專案收案條件**以 **「顯示專案收案條件」** 勾選展開，與臨床分開呈現。

#### 3.1.3 子頁籤：追蹤紀錄 vs 個案管理

- **追蹤紀錄**：列表可呈現多種狀態（依篩選）。須提供 **變更收案狀態** 介面（雛型為**彈窗**）：可切換 **待收案／收案／結案／不收案**，並依狀態填寫 **收案時間**、**結案時間／結案原因代碼**、**不收案原因** 等；等同 **確認收案**（→ `Enrolled` + `enrolledAt`）與 **不收案**（→ `Rejected` + `rejectReasonsJson`）之完整流程。操作權限：**個管／管理員**（`CaseStaff`，由 Razor 注入 `window.__crmConfig.caseStaff`）；醫師／唯讀不顯示操作或僅檢視。同頁注入 `window.__crmConfig.externalUrls`（`ehr`、`report`、`patientHome`）供列表捷徑組態（見 §6）。
- **個案管理**：**僅列示已收案（`Enrolled`）** 之個案；**未收案者不得出現於本頁籤**，須先於「追蹤紀錄」完成收案後，始進入後續個管作業（開啟個管紀錄、訪視等）。結案後是否仍顯示於本頁籤可依院方規則擴充（MVP 以 **僅 `Enrolled`** 為準）。

#### 3.1.4 API 對應（列表與變更狀態，MVP）

- `GET /api/cases?enrolledOnly=true`：僅 **收案**，供「個案管理」子頁籤。
- `GET /api/cases`：其餘查詢參數包含 `diseaseProgramId`、`status`、`intakeReplyStatus`、`chartNumber`、`patientName`、`admissionDateFrom`、`admissionDateTo`、`outpatientDateFrom`、`outpatientDateTo`、`page`、`pageSize`（**Clinical** 可讀）。**不含** `intakeReplyNote` 查詢篩選。
- `PATCH /api/cases/{id}`（**CaseStaff**）用於收案、結案、不收案及基本欄位更新。

### 3.2 個管紀錄彈窗（模組 B）

- **標題**：`編輯 OO疾病 個管紀錄` — 收案編號、頂部**快捷**：個、EHR、報告、病人首頁、整合照護、訪視歷程、評估紀錄 N 筆（MVP 可為連結占位或 `target=_blank` URL 設定）。
- **病人資訊區（唯讀）**：姓名、病歷號、性別年齡、生日（民國）、身高體重 BMI、語言／吸菸／職業、過去病史、科別／主治／床號、**收案條件**、**診斷日**、案件類別標籤、身分證、電話、是否追蹤、追蹤日期／備註等。
- **收案基本資料（可編）**：案件類別、個管師、收案醫師、預設填報醫師、地址電話、**指標統計**勾選、**追蹤**勾選與日期備註、**其他備註**；儲存時若規則要求「電話回寫病人主檔」，以 API 或訊息佇列列 Phase 2，MVP 可註記「同步請求」欄位。
- **收集狀態／案件狀態**：`待收案`｜`收案`｜`結案`｜`不收案`。
  - 收案：顯示**收案時間**。
  - 結案：加**結案原因**（下拉，**依計畫設定**）、**結案時間**。
  - 不收案：**不收案原因**（多選＋其他，**依計畫設定**）。
- **病程紀錄**：就醫起迄查詢；表格欄位：來源（門診／住院）、就醫日、科別、出院日、主治醫師、診斷（含 ICD）；**新增訪視紀錄**進入訪視編輯頁。
- **訪視紀錄**：訪視日、**療程**（訪視／電訪／其他）、**時序**（出院前、出院後 30 日、90 日、其他）、是否預約下次追蹤、**訪視對象**多選、主要照顧者；**評估表單區** — 依 `案件類別`／計畫綁定表單 ID 或 JSON Schema（MVP 可用一組通用欄位 + `metadata`）；支援新增與修改（PATCH）。
- **唯讀訪視**：與編輯同版式，供醫師與他職類檢視結構化主訴／評估（呼應參考圖 084828）。

### 3.3 追蹤計畫子頁籤

- 篩選：收案起迄、案件類別、個案狀態、**待追蹤**、**出院天數區間**（快速鈕：出院 30 日／90 日 — **天數與欄位依計畫設定**）。
- 表格：入院來源、入出院日、案號／案件類別、**出院前／出院 30 天／出院 90 天／其他**里程碑欄、照護備註（可儲存）。

### 3.4 個案管理狀態列表（多疾病入口）

依病人顯示計畫按鈕（心肌梗塞、糖尿病、OO疾病…）；點擊進入該計畫之訪視／個管流程；下方「其他個管」表：社工照會、居家等（可與同 `Case` 或 `RelatedServiceCase` 關聯 — MVP 可簡化為第二張表）。

---

## 4. 個案狀態機（與截圖一致）

```mermaid
stateDiagram-v2
  direction LR
  [*] --> PendingIntake
  PendingIntake --> Enrolled: 收案
  PendingIntake --> Rejected: 不收案
  PendingIntake --> Enrolled: 由待收案直接收案
  Enrolled --> Enrolled: 訪視迴圈
  Enrolled --> Closed: 結案
  Closed --> [*]
  Rejected --> [*]
```

與資料欄位：

- `待收案`：無收案時間或收案時間未填（依實作擇一）。
- `收案`：必填收案時間（可自動帶入首次儲存時間）。
- `結案`：結案時間 + 結案原因（設定表）。
- `不收案`：不收案原因（設定表）。

---

## 5. 資料模型擴充（EF Core + SQL Server）

在 `DiseaseProgram`、`Case`、`VisitRecord`、`CaseDocument`、`AuditLog` 等實體上，建議明確化（型別對應 SQL Server：`nvarchar`、`datetime2`、`bit`；JSON 欄位可用 **SQL Server 2022+ `json`** 或 `nvarchar(max)` 序列化）：

- **DiseaseProgram**：`Name`、`Code`；結案／不收案原因可為關聯表 **ProgramReasonOption**（`Type`=Close/Reject）或 JSON；**FollowUpMilestones**、**AssessmentFormRefs**、`Metadata`。
- **Case**：`EnrollmentNumber`、`Status`（enum 四態）、`EnrolledAt`、`ClosedAt`、`ClosedReasonId`、`RejectReasons`（多選關聯或 JSON）、`CaseCategory`、`AssigneeId`、指標統計／追蹤旗標與日期備註、`PatientSnapshot`（EMR 快取）。
- **VisitRecord**：`CaseId`、`VisitDate`、`VisitMode`、`Phase`、`NextFollowUpAt`、`Interviewees`、`PrimaryCaregiver`、`AssessmentPayload`（JSON）、建立／修改者與時間戳。
- **EncounterReference**：病程列表欄位；MVP 手動／匯入，Phase 2 HIS。
- **AuditLog**：實體類型、實體 Id、動作、摘要、使用者、時間。

**索引**：`IX_Case_Status_Program`、`IX_Case_EnrollmentNumber`、`IX_VisitRecord_Case_VisitDate` 等。

**連線**：`ConnectionStrings:DefaultConnection` 指向 **SQL Server**（本地／Docker／Azure SQL 可切換）。

---

## 6. 整合與 Phase 2

| 項目 | MVP | Phase 2 |
| ---- | --- | ------- |
| EHR／報告／病人首頁捷徑 | `Pages/Cases/Index.cshtml` 內 `window.__crmConfig.externalUrls`：`ehr`、`report`、`patientHome` 為 URL **字串模板**；支援佔位 `{chartNumber}`、`{enrollmentNumber}`、`{id}`（前端會 `encodeURIComponent`）。未填則列表按鈕 disabled。Vue 以 `target=_blank` 開啟 | SSO、帶病歷號 deeplink 與單一登入深化 |
| 就醫清單 | 手動／匯入 | HIS 就醫 API |
| 急診入院簡訊／系統通知收案醫師與個管 | 不實作 | ADT 訂閱 + 通知服務 |
| 電話回寫病人主檔 | 旗標記錄 | 呼叫主檔 API |
| 評估表單「院方正式表單」 | JSON 或嵌入 URL | 與表單引擎整合 |

---

## 7. 技術棧與架構

### 7.1 分層與職責

| 層級 | 技術 | 職責 |
| ---- | ---- | ---- |
| 伺服器頁面 | **Razor Pages**（.NET 8+） | 登入、版面、導覽、側欄、**伺服器端渲染**之簡單頁；預留 Vue **掛載點**（如 `div#crm-app`）。 |
| 互動 UI | **Vue 3**（Composition API + TypeScript） | 個管彈窗、多欄篩選列表、分頁籤、複雜表單（訪視時序、訪視對象、評估區）、**唯讀訪視**切換。 |
| 後端 API | **ASP.NET Core Web API** | **純 JSON**；可獨立網址；內含或參考 **EF Core** 與 `DbContext`。 |
| 資料存取 | **EF Core** + **Microsoft SQL Server** | 建議由 **Api**（或 **Infrastructure**）執行 Migrations。 |
| 驗證 | **Web**：Cookie／OpenID 登入由 Razor 處理；**Api**：**JWT Bearer** | **CORS**：Api 只允許 Web 來源；院所 AD／OIDC 可統一在登入流程換取 JWT。 |

### 7.2 獨立 API 站台（既定架構）

- **部署**：**兩個應用程式** — `Web`（Razor + 建置後的 Vue 靜態檔）與 `Api`（僅 Web API），可各別 **IIS**、**Windows 服務**、**Kestrel + 反向代理**或 **容器** 分開擴充與版控。
- **瀏覽器呼叫**：使用者在 `https://crm.hospital.local`，Vue 以 **絕對基底網址**（組態：`ApiBaseUrl`）呼叫 `https://api.hospital.local/api/...`，需 **CORS**。
- **權杖**：建議 **JWT**（含角色／Claim）。
- **替代模式（選用）**：**BFF**（Backend-for-Frontend）：Vue 只打同源 `/bff/api/*`，由 Web **HttpClient** 轉發至內網 Api。計畫預設仍以 **Vue → 獨立 Api** 為主，BFF 列為選項。

```mermaid
flowchart LR
  subgraph browser [Browser]
    Razor[Razor Pages]
    Vue[Vue 3]
  end
  subgraph webhost [Web 站台]
    Razor
    Vue
  end
  subgraph apihost [Api 站台]
    API[Web API]
    EF[EF Core]
  end
  DB[(SQL Server)]
  Vue -->|HTTPS JSON JWT| API
  Razor -->|選擇性導向或僅版面| Vue
  API --> EF
  EF --> DB
```

- **Vue 使用時機**：列表＋篩選＋子頁籤、個管紀錄大彈窗、病程與訪視等；建置由 **Vite** 輸出至 Web 專案 `wwwroot`。
- **API 契約**：REST 如 `/api/programs`、`/api/cases/{id}`、`/api/cases/{id}/visits`；**Swagger** 僅對內或開發環境開啟。

### 7.3 目錄結構（概念）

- `YourSolution.Web/` — Razor Pages、`wwwroot/`（含 Vue 建置產物）、`appsettings` 內 `ApiBaseUrl`（供注入頁面給 Vue）
- `YourSolution.Api/` — 獨立執行之 Web API、`Program.cs`、CORS、JWT、`Controllers`
- `YourSolution.Application/` — 服務介面與 DTO、驗證邏輯
- `YourSolution.Infrastructure/` — `DbContext`、EF Migrations
- `ClientApp/` — Vue 3 原始碼；`.env` 區分本機 Api 網址

### 7.4 與前版「Next.js」的對應

- 原 Next.js 元件 → **Vue 3 單檔元件（SFC）**；Tailwind 可沿用於 Vue 與 Razor（若全站統一樣式）。
- 原 Prisma → **EF Core 實體** + SQL Server Migration。

---

## 8. 實作里程碑（先合後分）

### 階段 A — 雛型／MVP（同源）

1. **Scaffold**：多專案結構 + **單一宿主**、EF Core SQL Server、Vue Vite → `wwwroot`、版面與掛載點。
2. **API + Vue**：Swagger/OpenAPI、Vue 打**同源** `/api`、驗證簡化；打通列表與個管彈窗。
3. **Schema**：實體與 Migration、計畫設定後台（原因與里程碑）。
4. **UI**：個管彈窗、收集狀態／收案基本資料、病程與訪視、追蹤列表與子頁籤。
5. **RBAC + Audit + Seed**：權限、稽核、種子與 README。
6. **追蹤篩選**：病歷號、姓名、住院／門診日期、收案狀態；個案管理僅已收案；變更收案狀態彈窗與 GET 查詢參數（對齊 §3）。

### 階段 B — 上線前（分站台）

1. **Split deploy**：將 Api 改為**獨立站台**部署；設定 CORS、JWT、`ApiBaseUrl`；Web 與 Api 各環境 `appsettings`；**業務服務與 Controller 盡量維持**。

---

## 9. 小結

本 PRD 將 **docs 截圖**轉成可實作的**欄位、狀態機、條件顯示、多疾病設定與跨職類可讀訪視**；**實作順序採先合後分**：雛型以 **Razor + Vue + 同源 API** 最快驗證，上線再落實 §7.2 之 **獨立 Api + CORS + JWT**。**EF Core + SQL Server** 全程共用，HIS 與通知仍於 Phase 2 銜接。

---

## 附錄：與原始計畫 todos 對照（已完成項目）

| 編號 | 內容摘要 | 狀態 |
| ---- | -------- | ---- |
| scaffold | 多專案方案、單一啟動、EF、Vue → wwwroot | 已完成 |
| schema | 實體與 Migration、User／Role 等 | 已完成 |
| api-vue | OpenAPI、Vue 同源 `/api`、列表＋彈窗 | 已完成 |
| split-deploy | Api 獨立站台、CORS、JWT、`ApiBaseUrl` | 已完成 |
| program-admin | 結案／不收案原因、追蹤里程碑、評估表單對應 | 已完成 |
| ui-case-modal | 個管彈窗：捷徑列、病人資訊、分頁 | 已完成 |
| ui-intake-footer | 收集狀態／案件狀態、時間與原因、稽核 | 已完成 |
| ui-course-visit | 病程、訪視、唯讀檢視 | 已完成 |
| list-followup | 篩選列、四子頁籤、追蹤計畫欄 | 已完成 |
| rbac-audit | 角色權限、AuditLog | 已完成 |
| seed-readme | 四計畫種子、示範個案、README | 已完成 |
| tracking-intake-filters | 追蹤篩選、個案管理、變更狀態彈窗 | 已完成 |

> 原始 Cursor 計畫檔：`.cursor/plans/疾病認證個案管理公版_6417c43e.plan.md`（若與本 PRD 衝突，以本 PRD 為準。）
