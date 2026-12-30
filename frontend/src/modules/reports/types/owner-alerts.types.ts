export interface OwnerAlertItem { id:string; titleAr:string; detailAr:string; severity:string; occurredAtUtc?:string|null; href?:string|null }
export interface OwnerAlertSection { code:string; titleAr:string; count:number; severity:string; summaryAr:string; href:string; items:OwnerAlertItem[] }
export interface OwnerAlertsResponse { businessDate:string; timeZoneId:string; totalCount:number; criticalCount:number; warningCount:number; sections:OwnerAlertSection[] }
