# 列表與追蹤（case-list）

OO 疾病追蹤病人列表：子頁籤、篩選、外部捷徑、變更收案狀態與列表 API 慣例（對應 PRD 模組 A）。

## 需求（Requirements）

### Requirement: 四個子頁籤

OO 疾病追蹤列表**應**（SHALL）提供子頁籤：**追蹤紀錄**、**個案管理**、**門診紀錄**、**追蹤計畫**。篩選列與 API 使用方式**應**對齊 PRD §3.1（追蹤紀錄使用「回覆狀態」；其餘非追蹤紀錄之子頁籤在適用處使用「個案狀態」）。

#### Scenario: 追蹤紀錄第一列使用回覆狀態

- **GIVEN** 使用者位於**追蹤紀錄**子頁籤
- **WHEN** 帶篩選載入列表
- **THEN** 第一列狀態篩選使用 **`intakeReplyStatus`**（類型 `IntakeReplyStatus`），**而非** `CaseStatus`

#### Scenario: 其餘子頁籤第一列使用個案狀態

- **GIVEN** 使用者位於**個案管理**、**門診紀錄**或**追蹤計畫**
- **WHEN** 套用第一列狀態篩選
- **THEN** 篩選使用 **`status`**（`CaseStatus`：待收案／收案／結案／不收案，對應實作端列舉）

### Requirement: 個案列表查詢 API

系統**應**（SHALL）提供 **`GET /api/cases`**，支援查詢參數包含：`diseaseProgramId`、`status`、`intakeReplyStatus`、`chartNumber`、`patientName`、`admissionDateFrom`、`admissionDateTo`、`outpatientDateFrom`、`outpatientDateTo`、`page`、`pageSize`。**`GET /api/cases?enrolledOnly=true`** **應**（SHALL）僅回傳已收案個案，供**個案管理**子頁籤使用。

#### Scenario: 僅已收案列表

- **GIVEN** 前端請求帶有 **`enrolledOnly=true`**
- **WHEN** API 回傳列表
- **THEN** 每一筆均為適合進入個管流程之**已收案**個案

#### Scenario: 不提供回覆備註關鍵字篩選

- **GIVEN** 呼叫端欲以回覆備註全文關鍵字篩選列表
- **WHEN** 呼叫 **`GET /api/cases`**
- **THEN** API **不得**（MUST NOT）支援 `intakeReplyNote` 關鍵字查詢（詳情／彈窗仍**得**顯示或編輯該欄位，MAY）

### Requirement: 住院與門診日期篩選

當**同時**設定住院與門診日期區間時，API **應**（SHALL）採 **AND** 語意：`EncounterReference` 須在入院窗內有**住院**來源紀錄，且在門診窗內有**門診**來源紀錄（以 `VisitedAt` 為準）。若無符合就診紀錄，該篩選軸生效時**不得**（MUST NOT）誤列該個案。

#### Scenario: 僅住院區間

- **GIVEN** 僅設定住院起迄
- **WHEN** 查詢列表
- **THEN** 僅依**住院**來源之就診紀錄套用該區間

### Requirement: 收案編號下方外部捷徑

列表**應**（SHALL）在收案編號欄下方顯示外部捷徑（EHR／報告／病人首頁），資料來源為 `window.__crmConfig.externalUrls`；對應 URL 模板未設定時，按鈕**應**停用，行為對齊 **Index.cshtml** 組態說明。

#### Scenario: 開啟連結並編碼識別碼

- **GIVEN** URL 模板含 `{chartNumber}`、`{enrollmentNumber}` 或 `{id}`
- **WHEN** 使用者點選捷徑
- **THEN** 客戶端開啟之 URL 已對適當參數做 **encodeURIComponent**

### Requirement: 案件類別徽章著色

系統**應**（SHALL）將**案件類別**以徽章顯示，顏色依 **`DiseaseProgram.Code`** 與種子對照一致（如 `PAIN_CARE`、`JOINT_REPLACEMENT`、`TBI`、`DEMENTIA`）。樣式**應**使用 Bootstrap 5.1 之 **`bg-*`**，**不得**使用 **`text-bg-*`**。

### Requirement: 變更收案狀態（CaseStaff）

系統**應**（SHALL）提供彈窗流程以變更 **待收案／收案／結案／不收案**，欄位符合 **`case-lifecycle`**（收案時間、結案時間／原因、不收案原因等）。此操作**應**開放給**個管／管理員**（**CaseStaff**，例如 `window.__crmConfig.caseStaff`）。醫師與唯讀角色**不得**取得破壞性操作（**得**僅檢視，MAY）。

#### Scenario: 透過 API 更新個案

- **GIVEN** CaseStaff 使用者確認合法狀態轉換
- **WHEN** 客戶端呼叫 **`PATCH /api/cases/{id}`**
- **THEN** 伺服端持久化狀態與 **`case-lifecycle`** 要求之必填欄位

### Requirement: 個案管理分頁僅已收案

**個案管理**子頁籤**應**（SHALL）**僅**列出狀態為 **`Enrolled`** 之個案；未完成收案者**不得**出現，須先於**追蹤紀錄**完成收案（MVP 僅 `Enrolled`；結案後是否列出由後續需求擴充，不在 MVP 預設內）。

#### Scenario: 待收案不出現在個案管理

- **GIVEN** 個案為待收案或已不收案
- **WHEN** 使用者開啟**個案管理**
- **THEN** 該個案不在清單中
