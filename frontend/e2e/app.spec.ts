import { expect, test, type Page } from '@playwright/test'

const heading = (page: Page, name: string | RegExp) => page.getByRole('heading', { level: 1, name })
const detail = (page: Page, label: string) =>
  page.locator('.detailgrid > div').filter({ has: page.locator('small', { hasText: new RegExp(`^${label}$`) }) }).locator('b')

/** Fails a test on uncaught errors and React/Ant Design console errors, not on expected HTTP error responses. */
test.beforeEach(({ page }) => {
  page.on('pageerror', (error) => { throw error })
  page.on('console', (message) => {
    if (message.type() === 'error' && !message.text().includes('Failed to load resource')) throw new Error(message.text())
  })
})

test('thiết bị: tạo, sửa, tải lại, ngừng áp dụng, xóa', async ({ page }) => {
  await page.goto('/')
  await expect(page).toHaveURL(/\/devices$/)
  await expect(page.locator('.stat b').first()).toHaveText('27')
  await page.getByRole('link', { name: 'Tạo mới' }).click()
  await expect(page.getByRole('spinbutton', { name: 'Số máy' })).toHaveValue('128')

  await page.getByLabel('Tên thiết bị').fill('Máy E2E')
  await page.getByLabel('Địa chỉ IP').fill('192.168.1.999')
  await page.getByRole('button', { name: 'Lưu thiết bị' }).click()
  await expect(page.getByText('Địa chỉ IP không hợp lệ')).toBeVisible()
  await page.getByLabel('Địa chỉ IP').fill('192.168.1.10')
  await page.getByRole('button', { name: 'Lưu thiết bị' }).click()
  await expect(page.locator('.notice.error')).toContainText('đã được dùng cho thiết bị khác')
  await page.getByLabel('Địa chỉ IP').fill('192.168.9.9')
  await page.getByRole('button', { name: 'Lưu thiết bị' }).click()
  await expect(heading(page, 'Máy E2E')).toBeVisible()

  await page.getByRole('link', { name: 'Chỉnh sửa' }).click()
  await page.getByLabel('Tên thiết bị').fill('Máy E2E đã sửa')
  await page.getByRole('link', { name: 'Hủy' }).click()
  await page.getByRole('button', { name: 'Ở lại' }).click()
  await page.getByLabel('Trạng thái máy').click()
  await page.getByTitle('Ngừng áp dụng').click()
  await page.getByRole('button', { name: 'Lưu thiết bị' }).click()
  await expect(heading(page, 'Máy E2E đã sửa')).toBeVisible()
  await page.reload()
  await expect(heading(page, 'Máy E2E đã sửa')).toBeVisible()
  await expect(page.locator('.paneltop .tag').first()).toHaveText('Ngừng áp dụng')

  await page.getByRole('link', { name: 'Xóa' }).click()
  await page.getByRole('button', { name: 'Xác nhận xóa' }).click()
  await expect(page).toHaveURL(/\/devices$/)
  await expect(page.locator('.stat b').first()).toHaveText('27')
})

test('thiết bị đã có dữ liệu không xóa được', async ({ page }) => {
  await page.goto('/devices/1/delete')
  await expect(page.getByText('Không thể xóa. Hãy ngừng áp dụng thay thế.')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Xác nhận xóa' })).toHaveCount(0)
})

test('danh sách: lọc, sắp xếp, phân trang nằm trong URL; ẩn cột được nhớ', async ({ page }) => {
  await page.goto('/devices')
  await page.getByTitle('2', { exact: true }).click()
  await expect(page).toHaveURL(/page=2/)
  await expect(page.getByRole('link', { name: '127', exact: true })).toBeVisible()
  await page.reload()
  await expect(page.getByRole('link', { name: '127', exact: true })).toBeVisible()

  await page.getByLabel('Tìm kiếm').first().fill('lễ tân')
  await page.getByRole('button', { name: 'Tìm kiếm' }).click()
  await expect(page).not.toHaveURL(/page=/)
  await expect(page.locator('.count')).toHaveText('3')
  await page.getByRole('columnheader', { name: 'Số máy' }).click()
  await page.getByRole('columnheader', { name: 'Số máy' }).click()
  await expect(page).toHaveURL(/sort=deviceNumber&dir=desc/)
  await expect(page.locator('tbody .link').first()).toHaveText('122')
  await page.goBack()
  await page.goBack()
  await page.goBack()
  await expect(page.locator('.count')).toHaveText('27')
  await expect(page.getByLabel('Tìm kiếm').first()).toHaveValue('')

  await page.getByRole('button', { name: 'Cột (9/9)' }).click()
  await page.getByRole('checkbox', { name: 'Ghi chú' }).click()
  await expect(page.getByRole('button', { name: 'Cột (8/9)' })).toBeVisible()
  await page.reload()
  await expect(page.getByRole('button', { name: 'Cột (8/9)' })).toBeVisible()

  await page.goto('/devices?page=99')
  await expect(page).toHaveURL(/page=2/)

  const download = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Xuất CSV' }).click()
  expect((await download).suggestedFilename()).toBe('devices.csv')
})

test('quản lý đồng bộ: sửa lịch, bật tắt hàng loạt', async ({ page }) => {
  await page.goto('/sync-management/25/edit')
  await page.getByLabel('Trạng thái lịch').click()
  await page.getByTitle('Đã bật').click()
  await page.getByRole('button', { name: 'Lưu cấu hình' }).click()
  await expect(page.getByText('Cần nhập lịch chạy để bật đồng bộ')).toBeVisible()
  await page.getByLabel('Lịch chạy').fill('Hằng ngày lúc 09:00')
  await page.getByRole('button', { name: 'Lưu cấu hình' }).click()
  await expect(heading(page, 'Chi tiết cấu hình đồng bộ')).toBeVisible()
  await expect(detail(page, 'Trạng thái lịch')).toHaveText('Đã bật')
  await expect(detail(page, 'Lần đồng bộ gần nhất')).toHaveText('—')

  await page.goto('/sync-management')
  await page.getByRole('button', { name: 'Tạm dừng tất cả' }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Tạm dừng tất cả' }).click()
  await expect(page.locator('.stat b').nth(1)).toHaveText('0')
  await page.getByRole('button', { name: 'Bật tất cả' }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Bật tất cả' }).click()
  await expect(page.getByText(/Đã cập nhật \d+ cấu hình, bỏ qua \d+/)).toBeVisible()
  await expect(page.locator('.stat b').nth(1)).not.toHaveText('0')
})

test('đồng bộ thủ công: xem trước, hủy khi sửa form, xác nhận, truy vết', async ({ page }) => {
  await page.goto('/manual-sync')
  const save = page.getByRole('button', { name: 'Đồng bộ dữ liệu' })
  await expect(save).toBeDisabled()
  await expect(page.getByRole('button', { name: 'Khởi động lại thiết bị' })).toBeDisabled()
  await expect(page.getByLabel('Địa chỉ IP')).toHaveValue('192.168.1.10')
  await page.getByLabel('Mật khẩu').fill('khong-duoc-gui')

  const request = page.waitForRequest('**/manual-sync/connect')
  await page.getByRole('button', { name: 'Kết nối giả lập' }).click()
  expect((await request).postData()).not.toContain('khong-duoc-gui')
  await expect(page.locator('.count')).toHaveText('4')
  await expect(save).toBeEnabled()

  await page.getByLabel('Mã chấm công').fill('000777')
  await expect(save).toBeDisabled()
  await page.getByLabel('Cổng mạng').fill('9999')
  await page.getByRole('button', { name: 'Kết nối giả lập' }).click()
  await expect(page.locator('.notice.error')).toContainText('không khớp với thiết bị đã khai báo')
  await page.getByLabel('Cổng mạng').fill('4370')
  await page.getByRole('button', { name: 'Kết nối giả lập' }).click()
  await expect(page.getByRole('cell', { name: '000777' })).toHaveCount(4)
  await expect(page.getByRole('cell', { name: '08:15:00', exact: true })).toBeVisible()
  await save.click()

  await expect(heading(page, /Chi tiết lịch sử #/)).toBeVisible()
  await expect(detail(page, 'Thành công')).toHaveText('4')
  await expect(detail(page, 'Mô phỏng')).toHaveText('Có')
  await page.getByRole('link', { name: '000777' }).first().click()
  await expect(heading(page, 'Chi tiết bản ghi chấm công')).toBeVisible()
  await expect(detail(page, 'Mã chấm công')).toHaveText('000777')
  await detail(page, 'Thiết bị').getByRole('link').click()
  await expect(detail(page, 'Trạng thái lần gần nhất')).toHaveText('Thành công')
})

test('import CSV: tệp lỗi, xem trước hỗn hợp, xác nhận, import lại toàn trùng', async ({ page }) => {
  await page.goto('/attendance-records')
  await expect(page.locator('.stat b').first()).not.toHaveText('—')
  await page.getByRole('link', { name: 'Import dữ liệu' }).click()
  const file = page.locator('#csvfile')
  const confirm = page.getByRole('button', { name: 'Xác nhận import' })
  await file.setInputFiles('../docs/samples/attendance-missing-column.csv')
  await expect(page.locator('.notice.error')).toContainText('device_number')
  await expect(confirm).toBeDisabled()

  await file.setInputFiles('../docs/samples/attendance-mixed.csv')
  await expect(page.getByText('Tổng: 8 · Hợp lệ: 2 · Trùng lặp: 2 · Lỗi: 4')).toBeVisible()
  await expect(page.getByText('Không có thiết bị số 999999.')).toBeVisible()
  await confirm.click()
  await expect(heading(page, /Chi tiết lịch sử #/)).toBeVisible()
  await expect(page.locator('.paneltop .tag').first()).toHaveText('Một phần')
  await expect(detail(page, 'Mô phỏng')).toHaveText('Không')
  await expect(page.getByRole('link', { name: 'NV,4005' })).toBeVisible()

  await page.goto('/attendance-records/import')
  await file.setInputFiles('../docs/samples/attendance-mixed.csv')
  await expect(page.getByText(/Hợp lệ: 0 · Trùng lặp: 4/)).toBeVisible()
  await expect(confirm).toBeDisabled()
})

test('lịch sử và chấm công: lọc ngày theo giờ Việt Nam, mở trực tiếp, sai ID', async ({ page }) => {
  await page.goto('/attendance-records/import')
  await page.locator('#csvfile').setInputFiles('../docs/samples/attendance-valid.csv')
  await page.getByRole('button', { name: 'Xác nhận import' }).click()
  await expect(detail(page, 'Thiết bị / nguồn')).toHaveText('Import CSV')

  await page.goto('/attendance-records?q=NV3001&fromDate=2026-12-20&toDate=2026-12-20')
  await expect(page.locator('.count')).toHaveText('2')
  await expect(page.getByRole('cell', { name: '23:59:59' })).toBeVisible()
  await expect(page.getByRole('cell', { name: '00:00:00' })).toBeVisible()
  await expect(page.getByRole('cell', { name: '20/12/2026' }).first()).toBeVisible()

  await page.goto('/sync-history?status=Failed')
  await expect(page.locator('.count')).toHaveText('3')
  await page.getByRole('link', { name: '21', exact: true }).click()
  await expect(page.getByText('Phiên này không lưu bản ghi chấm công nào.')).toBeVisible()

  for (const path of ['/devices/99999', '/devices/abc', '/sync-management/99999', '/sync-history/99999', '/attendance-records/99999', '/khong-co']) {
    await page.goto(path)
    await expect(heading(page, 'Không tìm thấy')).toBeVisible()
  }
})
