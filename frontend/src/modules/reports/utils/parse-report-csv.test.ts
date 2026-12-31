import { describe, expect, it } from 'vitest'
import { parseReportCsv } from './parse-report-csv'

describe('parseReportCsv', () => {
  it('parses quoted Arabic cells with commas, quotes and CRLF', () => {
    const csv = '\uFEFF"القسم","المقياس","القيمة"\r\n"المبيعات","صافي، شامل الخدمات","210"\r\n"المعلق","قال ""غير محسوم""","80"\r\n'
    expect(parseReportCsv(csv)).toEqual([
      ['القسم', 'المقياس', 'القيمة'],
      ['المبيعات', 'صافي، شامل الخدمات', '210'],
      ['المعلق', 'قال "غير محسوم"', '80'],
    ])
  })
})
