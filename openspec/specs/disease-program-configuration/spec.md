# 疾病計畫設定（disease-program-configuration）

各計畫的顯示名稱、代碼、結案／不收案原因、追蹤里程碑與評估綁定之設定能力。

## 需求（Requirements）

### Requirement: 計畫綁定之介面字串與代碼

系統**應**（SHALL）將列表篩選、徽章（Badge）、彈窗標題與里程碑標籤綁定至 **`DiseaseProgram`** 主檔，並至少具備 `Name` 與 `Code`（種子範例：`PAIN_CARE`、`JOINT_REPLACEMENT`、`TBI`、`DEMENTIA`）。

#### Scenario: 院方新增計畫不需分分支程式

- **GIVEN** 管理員透過設定建立新的 `DiseaseProgram`
- **WHEN** 使用者開啟該計畫的列表篩選或個案彈窗
- **THEN** 介面載入該計畫名稱與代碼，且**不需**為此新開應用程式分支（branch）

### Requirement: 結案與不收案原因選項

系統**應**（SHALL）依**計畫**提供結案原因、不收案原因選項，資料來自設定（例如 `ProgramReasonOption` 或等效模型），且**不得**僅為種子計畫寫死選項。

#### Scenario: 結案時選擇原因

- **GIVEN** 個案處於可結案並需選擇原因之狀態
- **WHEN** 使用者選擇結案原因
- **THEN** 僅顯示該 `DiseaseProgram` 已啟用的選項

### Requirement: 臨床條件與專案收案條件之 metadata

系統**應**（SHALL）在 `DiseaseProgram.Metadata`（JSON）中保存 **`clinicalCriteria`**（臨床符合條件）與 **`programCriteria`**（專案收案條件）。若舊資料僅有 **`intakeCriteria`**，遷移或種子啟動時**應**（SHALL）視為臨床條件，且**得**（MAY）改寫為雙欄位結構。

#### Scenario: 追蹤列表顯示臨床條件

- **GIVEN** 個案隸屬具 metadata 之計畫
- **WHEN** 使用者檢視追蹤列表列上之臨床條件區
- **THEN** 顯示該計畫之臨床條件內容

#### Scenario: 選擇性展開專案收案條件

- **GIVEN** metadata 中存在專案收案條件
- **WHEN** 使用者勾選「顯示專案收案條件」
- **THEN** 專案收案條件與臨床條件**分開**呈現（可展開／收合）

### Requirement: 追蹤里程碑可設定

系統**應**（SHALL）依 **`DiseaseProgram`** 設定追蹤計畫欄位與快速篩選（例如出院後 +30／+90 日等概念），使區間與欄位**不必**僅固定於種子計畫。

#### Scenario: 追蹤計畫分頁

- **GIVEN** 某計畫已定義追蹤里程碑
- **WHEN** 使用者開啟該計畫個案之「追蹤計畫」子頁籤
- **THEN** 里程碑欄與快速區間操作反映該計畫之設定
