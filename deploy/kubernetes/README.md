# Kubernetes 佈署說明

## 應用程式調整（已內建於程式）

- **Forwarded headers**：辨識 Ingress 傳入的 `X-Forwarded-Proto`，HTTPS 在入口終止時 Cookie／重新導向可正常運作。
- **健康檢查**：
  - `GET /health/live`：存活探測（僅程序本身）。
  - `GET /health/ready`：就緒探測（含 SQL Server 連線）。
- **容器埠**：映像預設 `ASPNETCORE_URLS=http://+:8080`。

## 組態

以環境變數覆寫連線字串（雙底線表示巢狀設定）：

```text
ConnectionStrings__DefaultConnection
```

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
