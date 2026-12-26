/** API enum value -> [Vietnamese label, tag colour]. */
export const statuses: Record<string, [string, string]> = {
  Active: ['Áp dụng', 'green'],
  Inactive: ['Ngừng áp dụng', 'gray'],
  Success: ['Thành công', 'green'],
  Partial: ['Một phần', 'amber'],
  Failed: ['Thất bại', 'red'],
  None: ['Chưa đồng bộ', 'gray'],
  Imported: ['Đã import', 'green'],
  Pending: ['Chưa import', 'amber'],
  Enabled: ['Đã bật', 'green'],
  Disabled: ['Tạm dừng', 'gray'],
  Valid: ['Hợp lệ', 'green'],
  Duplicate: ['Trùng lặp', 'amber'],
  Error: ['Lỗi', 'red'],
}

export const statusOptions = (...values: string[]) => values.map((value) => ({ value, label: statuses[value][0] }))
