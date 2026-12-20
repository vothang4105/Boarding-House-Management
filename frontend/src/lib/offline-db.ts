import Dexie, { type Table } from "dexie";
import type { ElectricityBuildingSheet } from "@/types/api";

/**
 * FR-18, NFR-09: Cấu trúc bản ghi chỉ số điện ngoại tuyến
 * Lưu trữ cục bộ trên thiết bị Quản lý dãy khi mất kết nối mạng
 */
export interface PendingElectricityReading {
  id?: number;
  clientSyncId: string;
  buildingId?: string;
  roomId: string;
  roomNumber: string;
  month: string; // Định dạng YYYY-MM (ví dụ: "2026-11")
  oldIndex: number;
  oldIndexOverride?: number | null;
  newIndex: number;
  consumptionKWh: number;
  photoBlob?: Blob;
  photoName?: string;
  recordedAt: string; // ISO string
  syncStatus: "PENDING" | "SYNCED" | "FAILED";
  errorMessage?: string;
}

export interface CachedElectricitySheetRecord {
  cacheKey: string; // `${buildingId}::${billingMonth}`
  buildingId: string;
  billingMonth: string;
  sheet: ElectricityBuildingSheet;
  cachedAt: string;
}

export function generateClientSyncId(): string {
  if (typeof crypto !== "undefined" && typeof crypto.randomUUID === "function") {
    return crypto.randomUUID();
  }
  // Fallback chuẩn định dạng UUID v4 nếu môi trường không có crypto.randomUUID
  return "xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx".replace(/[xy]/g, (c) => {
    const r = (Math.random() * 16) | 0;
    const v = c === "x" ? r : (r & 0x3) | 0x8;
    return v.toString(16);
  });
}

export class MbhmsOfflineDb extends Dexie {
  pendingElectricityReadings!: Table<PendingElectricityReading, number>;
  cachedElectricitySheets!: Table<CachedElectricitySheetRecord, string>;

  constructor() {
    super("MbhmsOfflineDb");
    this.version(1).stores({
      pendingElectricityReadings: "++id, roomId, month, syncStatus, recordedAt",
    });
    this.version(2)
      .stores({
        pendingElectricityReadings:
          "++id, clientSyncId, buildingId, roomId, month, [roomId+month], syncStatus, recordedAt",
        cachedElectricitySheets: "cacheKey, buildingId, billingMonth, cachedAt",
      })
      .upgrade(async (tx) => {
        await tx
          .table<PendingElectricityReading>("pendingElectricityReadings")
          .toCollection()
          .modify((item) => {
            if (!item.clientSyncId) {
              item.clientSyncId = generateClientSyncId();
            }
          });
      });
  }

  async saveReading(data: {
    roomId: string;
    roomNumber: string;
    month: string;
    oldIndex: number;
    newIndex: number;
    recordedAt: string;
    syncStatus?: "PENDING" | "SYNCED" | "FAILED" | string;
    buildingId?: string;
    oldIndexOverride?: number | null;
    photoBlob?: Blob;
    photoName?: string;
  }): Promise<number> {
    return await upsertPendingElectricityReading({
      buildingId: data.buildingId,
      roomId: data.roomId,
      roomNumber: data.roomNumber,
      month: data.month,
      oldIndex: data.oldIndex,
      oldIndexOverride: data.oldIndexOverride,
      newIndex: data.newIndex,
      photoBlob: data.photoBlob,
      photoName: data.photoName,
      recordedAt: data.recordedAt,
    });
  }
}

export const offlineDb = new MbhmsOfflineDb();
export const db = offlineDb;

export async function upsertPendingElectricityReading(data: {
  buildingId?: string;
  roomId: string;
  roomNumber: string;
  month: string;
  oldIndex: number;
  oldIndexOverride?: number | null;
  newIndex: number;
  photoBlob?: Blob;
  photoName?: string;
  recordedAt: string;
}): Promise<number> {
  const existing = await offlineDb.pendingElectricityReadings
    .where("[roomId+month]")
    .equals([data.roomId, data.month])
    .first();

  const clientSyncId = generateClientSyncId();
  const payload: PendingElectricityReading = {
    clientSyncId,
    buildingId: data.buildingId,
    roomId: data.roomId,
    roomNumber: data.roomNumber,
    month: data.month,
    oldIndex: data.oldIndex,
    oldIndexOverride: data.oldIndexOverride ?? null,
    newIndex: data.newIndex,
    consumptionKWh: Math.max(0, data.newIndex - data.oldIndex),
    photoBlob: data.photoBlob ?? existing?.photoBlob,
    photoName: data.photoName ?? existing?.photoName,
    recordedAt: data.recordedAt,
    syncStatus: "PENDING",
    errorMessage: undefined,
  };

  if (existing?.id !== undefined) {
    await offlineDb.pendingElectricityReadings.update(existing.id, payload);
    return existing.id;
  }

  return await offlineDb.pendingElectricityReadings.add(payload);
}

export async function getPendingReadings(): Promise<PendingElectricityReading[]> {
  return await offlineDb.pendingElectricityReadings
    .where("syncStatus")
    .anyOf(["PENDING", "FAILED"])
    .toArray();
}

export async function removePendingByClientSyncIds(clientSyncIds: string[]): Promise<void> {
  if (clientSyncIds.length === 0) return;
  await offlineDb.pendingElectricityReadings
    .where("clientSyncId")
    .anyOf(clientSyncIds)
    .delete();
}

export async function markPendingReadingFailed(
  clientSyncId: string,
  errorMessage: string
): Promise<void> {
  await offlineDb.pendingElectricityReadings
    .where("clientSyncId")
    .equals(clientSyncId)
    .modify({
      syncStatus: "FAILED",
      errorMessage,
    });
}

export async function cacheBuildingSheet(sheet: ElectricityBuildingSheet): Promise<void> {
  if (!sheet.buildingId || !sheet.billingMonth) return;
  const cacheKey = `${sheet.buildingId}::${sheet.billingMonth}`;
  await offlineDb.cachedElectricitySheets.put({
    cacheKey,
    buildingId: sheet.buildingId,
    billingMonth: sheet.billingMonth,
    sheet,
    cachedAt: new Date().toISOString(),
  });
}

export async function getCachedBuildingSheet(
  buildingId: string,
  billingMonth: string
): Promise<ElectricityBuildingSheet | null> {
  if (!buildingId || !billingMonth) return null;
  const record = await offlineDb.cachedElectricitySheets.get(`${buildingId}::${billingMonth}`);
  return record?.sheet ?? null;
}

export async function savePendingReading(
  reading: Omit<PendingElectricityReading, "id" | "clientSyncId"> & { clientSyncId?: string }
): Promise<number> {
  return await offlineDb.pendingElectricityReadings.add({
    ...reading,
    clientSyncId: reading.clientSyncId || generateClientSyncId(),
    syncStatus: "PENDING",
  });
}

export async function markReadingSynced(id: number): Promise<void> {
  await offlineDb.pendingElectricityReadings.update(id, {
    syncStatus: "SYNCED",
  });
}

export async function clearSyncedReadings(): Promise<void> {
  await offlineDb.pendingElectricityReadings
    .where("syncStatus")
    .equals("SYNCED")
    .delete();
}
