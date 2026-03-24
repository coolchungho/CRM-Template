import { test, expect } from '@playwright/test'

test.describe('畫面煙霧測試', () => {
  test('登入頁顯示標題與表單', async ({ page }) => {
    await page.goto('/Account/Login')
    await expect(page.getByRole('heading', { name: /疾病認證個案管理/ })).toBeVisible()
    await expect(page.getByLabel('Email')).toBeVisible()
    await expect(page.getByLabel('密碼')).toBeVisible()
    await expect(page.getByRole('button', { name: '登入' })).toBeVisible()
  })

  test('個管登入後可開啟追蹤列表頁並載入 Vue', async ({ page }) => {
    await page.goto('/Account/Login')
    await page.getByLabel('Email').fill('cm@local')
    await page.getByLabel('密碼').fill('Cm123!')
    await page.getByRole('button', { name: '登入' }).click()

    await expect(page).toHaveURL(/\/?$/)
    await expect(page.getByRole('heading', { name: '疾病認證個案管理公版' })).toBeVisible()

    await page.goto('/Cases')
    await expect(page.getByRole('heading', { name: 'OO疾病 追蹤紀錄病人列表' })).toBeVisible()

    await expect(page.getByRole('tablist')).toBeVisible()
    await expect(page.getByRole('button', { name: '追蹤紀錄' })).toBeVisible()

    const app = page.locator('#crm-app')
    await expect(app).toBeVisible()
    // 篩選列「案件類別」下拉（頁面上另有表格欄「案件類別」，避免 getByText 重複）
    await expect(app.locator('.crm-root .form-select').first()).toBeVisible({ timeout: 15_000 })
  })
})
