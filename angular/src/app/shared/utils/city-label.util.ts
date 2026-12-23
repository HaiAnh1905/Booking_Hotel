/**
 * Chuẩn hóa tên thành phố/tỉnh hiển thị ngắn gọn, tránh lặp "Thành phố..." gây cắt dấu "..." (RM-036).
 * Ví dụ:
 * - "Thành phố Đà Nẵng" -> "Đà Nẵng"
 * - "Thành phố Hà Nội" -> "Hà Nội"
 * - "Thành phố Hồ Chí Minh" -> "TP. Hồ Chí Minh"
 * - "Tỉnh Khánh Hòa" -> "Khánh Hòa"
 */
export function formatShortCityName(rawCity?: string | null): string {
  const trimmed = (rawCity || '').trim();
  if (!trimmed) return '';

  const normalizedLower = trimmed.toLowerCase();
  if (
    normalizedLower === 'thành phố hồ chí minh' ||
    normalizedLower === 'tp hồ chí minh' ||
    normalizedLower === 'tp. hồ chí minh' ||
    normalizedLower === 'ho chi minh city'
  ) {
    return normalizedLower === 'ho chi minh city' ? 'Ho Chi Minh City' : 'TP. Hồ Chí Minh';
  }

  return trimmed
    .replace(/(^|,\s*)(thành phố|tp\.?|tỉnh)\s+/gi, '$1')
    .replace(/\s{2,}/g, ' ')
    .trim();
}
