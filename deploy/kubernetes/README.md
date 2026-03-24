# Kubernetes 佈署說明

## 應用程式調整（已內建於程式）

- **Forwarded headers**：僅當設定 **`ForwardedHeaders:TrustedNetworks`**（CIDR，例如叢集／入口所在網段）或 **`ForwardedHeaders:TrustedProxies`**（明確代理 IP）時，才會信任 `X-Forwarded-*`；未設定時僅信任本機預設，避免任意客戶端偽造。佈署於 Ingress 後方時請務必設定信任網段（宜盡量縮小範圍）。
- **健康檢查**：
  - `GET /health/live`：存活探測（僅程序本身）。
  - `GET /health/ready`：就緒探測（含 SQL Server 連線）。
- **容器埠**：映像預設 `ASPNETCORE_URLS=http://+:8080`。

## 組態

以環境變數覆寫連線字串（雙底線表示巢狀設定）：

```text
ConnectionStrings__DefaultConnection
```

**Ingress 範例**（依實際 VPC／節點網段調整，勿使用過大的 0.0.0.0/0）：

```text
ForwardedHeaders__TrustedNetworks__0=10.0.0.0/8
ForwardedHeaders__TrustedNetworks__1=172.16.0.0/12
```

或於 ConfigMap／`appsettings.Production.json` 設定 `ForwardedHeaders:TrustedNetworks` 陣列。

## 建置映像

於專案根目錄（含 `Dockerfile` 處）：

```bash
docker build -t your-registry/crm-web:latest .
```

## 建立 Secret 並套用

```bash
kubectl apply -f deploy/kubernetes/secret.yaml
# 或
kubectl create secret generic crm-secrets --from-literal=connection-string='Server=...;...'
kubectl apply -f deploy/kubernetes/deployment.yaml
kubectl apply -f deploy/kubernetes/service.yaml
```

請將 `deployment.yaml` 內 `image: your-registry/crm-web:latest` 改為實際映像位址。

## 資料庫

叢集內需可連線之 **SQL Server**（或 Azure SQL 等）。本機 LocalDB 無法在一般容器內使用。

## 正式環境建議

- 將 **Migration／種子** 改為 CI/CD Job 或 Init Job，避免每個 Pod 同時執行 `MigrateAsync`（目前 `DbSeeder` 仍於啟動時遷移；多副本時請評估鎖定或改流程）。
- 使用 **Ingress TLS**、**NetworkPolicy**、**資源限制** 與 **Pod 中斷預算（PDB）**。
