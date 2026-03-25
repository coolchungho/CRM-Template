# 個案生命週期（case-lifecycle）

與收案／收集流程一致之個案狀態狀態機與欄位必填規則。

## 需求（Requirements）

### Requirement: 四種主要個案狀態

系統**應**（SHALL）支援狀態 **`PendingIntake`**、**`Enrolled`**、**`Closed`**、**`Rejected`**（畫面用語**得**對應為 待收案／收案／結案／不收案，MAY）。

#### Scenario: 待收案轉為收案

- **GIVEN** 個案為待收案（pending intake）
- **WHEN** 人員確認收案（「收案」）
- **THEN** 個案狀態為 **`Enrolled`**，且**應**（SHALL）記錄收案時間（`EnrolledAt` 或等效欄位）

#### Scenario: 待收案轉為不收案

- **GIVEN** 個案為待收案
- **WHEN** 人員執行不收案（「不收案」）
- **THEN** 個案狀態為 **`Rejected`**，且**應**（SHALL）記錄來自計畫設定之不收案原因

#### Scenario: 收案後結案

- **GIVEN** 個案為收案中（`Enrolled`）
- **WHEN** 人員以設定之結案原因與結案時間完成結案
- **THEN** 個案狀態為 **`Closed`**

### Requirement: 各狀態之欄位要件

系統**應**（SHALL）落實以下約束：

- **`Enrolled`**：收案時間必填（**得**於首次儲存帶入預設值，MAY）。
- **`Closed`**：結案時間與結案原因（來自設定）必填。
- **`Rejected`**：不收案原因（來自設定）必填。

#### Scenario: 結案資料不完整

- **GIVEN** 使用者嘗試將狀態設為結案
- **WHEN** 結案時間或結案原因缺失
- **THEN** 系統**不得**（MUST NOT）寫入不一致的結案狀態
