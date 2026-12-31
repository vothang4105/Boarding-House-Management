"use client";

import * as React from "react";
import axios from "axios";
import { useLiveQuery } from "dexie-react-hooks";
import { toast } from "sonner";
import {
  AlertTriangle,
  BarChart3,
  Camera,
  CheckCircle2,
  CloudOff,
  CloudUpload,
  Eye,
  Gauge,
  Loader2,
  Lock,
  RefreshCw,
  Save,
  Search,
  SlidersHorizontal,
  WifiOff,
  Zap,
} from "lucide-react";
import { AppShell } from "@/components/layout/AppShell";
import { RoleGuard } from "@/components/auth/RoleGuard";
import { useAuth } from "@/providers/AuthProvider";
import {
  FilePreviewModal,
  type PreviewFileItem,
} from "@/components/common/FilePreviewModal";
import { RoomElectricityHistoryPanel } from "@/components/electricity/RoomElectricityHistoryPanel";
import { Button } from "@/components/ui/button";
import { Badge } from "@/components/ui/badge";
import { Input } from "@/components/ui/input";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import {
  buildingsApi,
  electricityApi,
  resolveMediaUrl,
  utilityPricesApi,
} from "@/lib/api-client";
import {
  cacheBuildingSheet,
  getCachedBuildingSheet,
  getPendingReadings,
  markPendingReadingFailed,
  offlineDb,
  removePendingByClientSyncIds,
  upsertPendingElectricityReading,
  type PendingElectricityReading,
} from "@/lib/offline-db";
import { formatVND, formatVNDInput, parseVNDInput } from "@/lib/formatters";
import type {
  ApiResponse,
  BuildingItem,
  ElectricityBuildingSheet,
  ElectricityRoomReadingRow,
  UtilityPrices,
} from "@/types/api";

interface RowDraft {
  oldIndexInput: string;
  newIndexInput: string;
  photoFile: File | null;
  dirty: boolean;
}

function getCurrentMonthLocal(): string {
  const now = new Date();
  const y = now.getFullYear();
  const m = String(now.getMonth() + 1).padStart(2, "0");
  return `${y}-${m}`;
}

function computeRowPreview(
  row: ElectricityRoomReadingRow,
  draft: RowDraft | undefined,
  unitPrice: number
) {
  const effectiveOld =
    !row.hasPreviousReading && draft?.oldIndexInput !== undefined && draft.oldIndexInput !== ""
      ? Number(draft.oldIndexInput)
      : row.oldIndex;

  const rawNew = draft?.newIndexInput ?? "";
  if (rawNew.trim() === "") {
    return {
      hasValue: false as const,
      effectiveOld,
      invalid: false,
      usageKwh: 0,
      estimatedAmount: 0,
      isAbnormal: false,
      abnormalPercentage: null as number | null,
    };
  }

  const parsedNew = Number(rawNew);
  if (!Number.isFinite(parsedNew) || !Number.isFinite(effectiveOld) || parsedNew < 0 || effectiveOld < 0) {
    return {
      hasValue: true as const,
      effectiveOld,
      invalid: true,
      usageKwh: 0,
      estimatedAmount: 0,
      isAbnormal: false,
      abnormalPercentage: null as number | null,
    };
  }

  if (parsedNew < effectiveOld) {
    return {
      hasValue: true as const,
      effectiveOld,
      invalid: true,
      usageKwh: parsedNew - effectiveOld,
      estimatedAmount: 0,
      isAbnormal: false,
      abnormalPercentage: null as number | null,
    };
  }

  const usageKwh = parsedNew - effectiveOld;
  const estimatedAmount = usageKwh * unitPrice;
  const avg3 = row.avgUsageLast3MonthsKwh;
  const abnormalPercentage =
    avg3 && avg3 > 0 ? Math.round((usageKwh / avg3) * 1000) / 10 : null;
  const isAbnormal = Boolean(avg3 && avg3 > 0 && usageKwh > avg3 * 2);

  return {
    hasValue: true as const,
    effectiveOld,
    invalid: false,
    usageKwh,
    estimatedAmount,
    isAbnormal,
    abnormalPercentage,
  };
}

function isNetworkFailure(error: unknown): boolean {
  if (typeof navigator !== "undefined" && !navigator.onLine) {
    return true;
  }
  if (axios.isAxiosError(error)) {
    return !error.response || error.code === "ERR_NETWORK" || error.code === "ECONNABORTED";
  }
  return false;
}

function ElectricityContent() {
  const { user } = useAuth();
  const isOwner = user?.role === "OWNER";

  const [buildings, setBuildings] = React.useState<BuildingItem[]>([]);
  const [selectedBuildingId, setSelectedBuildingId] = React.useState("");
  const [billingMonth, setBillingMonth] = React.useState("");
  const [searchKeyword, setSearchKeyword] = React.useState("");
  const [onlyOccupied, setOnlyOccupied] = React.useState(false);

  const [sheet, setSheet] = React.useState<ElectricityBuildingSheet | null>(null);
  const [drafts, setDrafts] = React.useState<Record<string, RowDraft>>({});
  const [loading, setLoading] = React.useState(true);
  const [savingRoomId, setSavingRoomId] = React.useState<string | null>(null);
  const [savingAll, setSavingAll] = React.useState(false);

  // Đơn giá dịch vụ do Chủ nhà cấu hình (Điện, Nước, Internet, Rác, Giữ xe)
  const [utilityPrices, setUtilityPrices] = React.useState<UtilityPrices | null>(null);
  const [priceDialogOpen, setPriceDialogOpen] = React.useState(false);
  const [priceElectricity, setPriceElectricity] = React.useState("3500");
  const [priceWater, setPriceWater] = React.useState("100000");
  const [priceInternet, setPriceInternet] = React.useState("50000");
  const [priceWaste, setPriceWaste] = React.useState("20000");
  const [priceParking, setPriceParking] = React.useState("100000");
  const [savingPrices, setSavingPrices] = React.useState(false);

  // Dialog Lịch sử tiêu thụ điện 12 tháng & dự toán dịch vụ của 1 phòng
  const [historyTargetRoom, setHistoryTargetRoom] = React.useState<{
    roomId: string;
    roomNumber: string;
  } | null>(null);

  // Trạng thái mạng & hàng đợi đồng bộ ngoại tuyến
  const [isOnline, setIsOnline] = React.useState(true);
  const [loadedFromCache, setLoadedFromCache] = React.useState(false);
  const [syncingQueue, setSyncingQueue] = React.useState(false);
  const syncingRef = React.useRef(false);

  const pendingReadings = useLiveQuery(
    () =>
      offlineDb.pendingElectricityReadings
        .where("syncStatus")
        .anyOf(["PENDING", "FAILED"])
        .toArray(),
    []
  );

  const pendingByRoomMonth = React.useMemo(() => {
    const map = new Map<string, PendingElectricityReading>();
    for (const item of pendingReadings ?? []) {
      map.set(`${item.roomId}::${item.month}`, item);
    }
    return map;
  }, [pendingReadings]);

  // Xem ảnh công tơ trực tiếp qua Signed URL 15 phút
  const [openingPhotoId, setOpeningPhotoId] = React.useState<string | null>(null);
  const [previewOpen, setPreviewOpen] = React.useState(false);
  const [previewFiles, setPreviewFiles] = React.useState<PreviewFileItem[]>([]);
  const photoInputRef = React.useRef<HTMLInputElement | null>(null);
  const photoTargetRoomIdRef = React.useRef<string | null>(null);

  React.useEffect(() => {
    setBillingMonth(getCurrentMonthLocal());
    if (typeof navigator !== "undefined") {
      setIsOnline(navigator.onLine);
    }
  }, []);

  const loadUtilityPrices = React.useCallback(async () => {
    try {
      const res = await utilityPricesApi.get();
      if (res.success && res.data) {
        setUtilityPrices(res.data);
      }
    } catch {
      // Giữ nguyên giá mặc định khi ngoại tuyến
    }
  }, []);

  React.useEffect(() => {
    void loadUtilityPrices();
  }, [loadUtilityPrices]);

  const openPriceDialog = () => {
    setPriceElectricity(formatVNDInput(utilityPrices?.electricityUnitPrice ?? sheet?.unitPricePerKwh ?? 3500));
    setPriceWater(formatVNDInput(utilityPrices?.waterUnitPricePerPerson ?? 100000));
    setPriceInternet(formatVNDInput(utilityPrices?.internetUnitPricePerPerson ?? 50000));
    setPriceWaste(formatVNDInput(utilityPrices?.wasteUnitPricePerRoom ?? 20000));
    setPriceParking(formatVNDInput(utilityPrices?.parkingUnitPricePerVehicle ?? 100000));
    setPriceDialogOpen(true);
  };

  const handleSaveUtilityPrices = async (event: React.FormEvent) => {
    event.preventDefault();
    const values = {
      electricityUnitPrice: parseVNDInput(priceElectricity),
      waterUnitPricePerPerson: parseVNDInput(priceWater),
      internetUnitPricePerPerson: parseVNDInput(priceInternet),
      wasteUnitPricePerRoom: parseVNDInput(priceWaste),
      parkingUnitPricePerVehicle: parseVNDInput(priceParking),
    };

    if (
      Object.values(values).some(
        (v) => !Number.isInteger(v) || v < 0 || v > 10_000_000
      )
    ) {
      toast.error("Tất cả đơn giá phải là số nguyên không âm hợp lệ.");
      return;
    }

    setSavingPrices(true);
    try {
      const res = await utilityPricesApi.update(values);
      if (res.success && res.data) {
        setUtilityPrices(res.data);
        setPriceDialogOpen(false);
        toast.success(res.message || "Cập nhật đơn giá dịch vụ thành công.");
        await loadSheet();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể cập nhật đơn giá dịch vụ.");
      } else {
        toast.error("Không thể cập nhật đơn giá dịch vụ.");
      }
    } finally {
      setSavingPrices(false);
    }
  };

  React.useEffect(() => {
    let active = true;
    void buildingsApi
      .list()
      .then((res) => {
        if (!active || !res.success || !res.data) return;
        setBuildings(res.data);
        try {
          window.localStorage.setItem("mbhms_cached_buildings", JSON.stringify(res.data));
        } catch {
          // Bỏ qua nếu bộ nhớ trình duyệt bị giới hạn
        }
        if (res.data.length > 0) {
          setSelectedBuildingId((prev) => prev || res.data![0].id);
        } else {
          setLoading(false);
        }
      })
      .catch(() => {
        if (!active) return;
        try {
          const cachedRaw = window.localStorage.getItem("mbhms_cached_buildings");
          if (cachedRaw) {
            const cachedList = JSON.parse(cachedRaw) as BuildingItem[];
            if (Array.isArray(cachedList) && cachedList.length > 0) {
              setBuildings(cachedList);
              setSelectedBuildingId((prev) => prev || cachedList[0].id);
              return;
            }
          }
        } catch {
          // Bỏ qua lỗi đọc cache
        }
        setLoading(false);
      });
    return () => {
      active = false;
    };
  }, []);

  const hydrateDraftsFromSheet = React.useCallback(
    async (data: ElectricityBuildingSheet) => {
      const queued = await getPendingReadings();
      const queuedMap = new Map<string, PendingElectricityReading>();
      for (const item of queued) {
        if (item.month === data.billingMonth) {
          queuedMap.set(item.roomId, item);
        }
      }

      const next: Record<string, RowDraft> = {};
      for (const row of data.rooms) {
        const pendingItem = queuedMap.get(row.roomId);
        if (pendingItem) {
          next[row.roomId] = {
            oldIndexInput: String(
              pendingItem.oldIndexOverride ?? pendingItem.oldIndex ?? row.oldIndex
            ),
            newIndexInput: String(pendingItem.newIndex),
            photoFile: null,
            dirty: false,
          };
        } else {
          next[row.roomId] = {
            oldIndexInput: String(row.oldIndex),
            newIndexInput:
              row.currentReading !== null ? String(row.currentReading.newIndex) : "",
            photoFile: null,
            dirty: false,
          };
        }
      }
      setDrafts(next);
    },
    []
  );

  const loadSheet = React.useCallback(async () => {
    if (!billingMonth) return;
    setLoading(true);
    try {
      const res = await electricityApi.getSheet({
        buildingId: selectedBuildingId || undefined,
        billingMonth,
      });
      if (res.success && res.data) {
        setSheet(res.data);
        setLoadedFromCache(false);
        await cacheBuildingSheet(res.data);
        await hydrateDraftsFromSheet(res.data);
      }
    } catch (error) {
      if (isNetworkFailure(error) && selectedBuildingId) {
        const cached = await getCachedBuildingSheet(selectedBuildingId, billingMonth);
        if (cached) {
          setSheet(cached);
          setLoadedFromCache(true);
          await hydrateDraftsFromSheet(cached);
          return;
        }
      }

      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể tải bảng ghi chỉ số điện.");
      } else {
        toast.error("Không thể tải bảng ghi chỉ số điện.");
      }
    } finally {
      setLoading(false);
    }
  }, [selectedBuildingId, billingMonth, hydrateDraftsFromSheet]);

  const syncPendingQueue = React.useCallback(
    async (silentIfEmpty = false) => {
      if (syncingRef.current) return;
      if (typeof navigator !== "undefined" && !navigator.onLine) {
        if (!silentIfEmpty) {
          toast.error("Thiết bị đang ngoại tuyến. Vui lòng thử lại khi có mạng.");
        }
        return;
      }

      const queue = await getPendingReadings();
      if (queue.length === 0) {
        if (!silentIfEmpty) {
          toast.info("Không có chỉ số điện nào đang chờ đồng bộ.");
        }
        return;
      }

      syncingRef.current = true;
      setSyncingQueue(true);

      let totalSynced = 0;
      let totalFailed = 0;
      const abnormalMessages: string[] = [];

      try {
        const withoutPhoto = queue.filter((item) => !item.photoBlob);
        const withPhoto = queue.filter((item) => Boolean(item.photoBlob));

        // 1. Đồng bộ lô qua POST /api/electricity-readings/sync-batch (tối đa 100 bản ghi/lô)
        for (let i = 0; i < withoutPhoto.length; i += 100) {
          const chunk = withoutPhoto.slice(i, i + 100);
          const res = await electricityApi.syncBatch({
            readings: chunk.map((item) => ({
              clientSyncId: item.clientSyncId,
              roomId: item.roomId,
              billingMonth: item.month,
              newIndex: item.newIndex,
              oldIndexOverride: item.oldIndexOverride ?? null,
              recordedAt: item.recordedAt,
            })),
          });

          if (res.success && res.data) {
            const toRemove = [
              ...res.data.syncedIds,
              ...res.data.alreadySyncedIds,
            ];
            await removePendingByClientSyncIds(toRemove);
            totalSynced += res.data.syncedCount + res.data.alreadySyncedIds.length;

            for (const failed of res.data.failedItems) {
              totalFailed++;
              await markPendingReadingFailed(failed.clientSyncId, failed.errorMessage);
            }

            for (const alert of res.data.abnormalAlerts) {
              abnormalMessages.push(
                `Phòng ${alert.roomNumber}: ${alert.usageKwh} kWh (${alert.abnormalPercentage}% TB)`
              );
            }
          }
        }

        // 2. Đồng bộ riêng các bản ghi có đính kèm ảnh công tơ
        for (const item of withPhoto) {
          try {
            const fileName = item.photoName || `cong-to-${item.roomNumber}.jpg`;
            const fileType = item.photoBlob?.type || "image/jpeg";
            const file = new File([item.photoBlob!], fileName, { type: fileType });
            const res = await electricityApi.upsertWithPhoto(
              {
                roomId: item.roomId,
                billingMonth: item.month,
                newIndex: item.newIndex,
                oldIndexOverride: item.oldIndexOverride ?? null,
                clientSyncId: item.clientSyncId,
                recordedAt: item.recordedAt,
              },
              file
            );

            if (res.success && res.data) {
              await removePendingByClientSyncIds([item.clientSyncId]);
              totalSynced++;
              if (res.data.isAbnormal && res.data.abnormalWarningMessage) {
                abnormalMessages.push(res.data.abnormalWarningMessage);
              }
            }
          } catch (error) {
            if (isNetworkFailure(error)) {
              throw error;
            }
            totalFailed++;
            const errMsg = axios.isAxiosError<ApiResponse<null>>(error)
              ? error.response?.data?.message || "Đồng bộ thất bại."
              : "Đồng bộ thất bại.";
            await markPendingReadingFailed(item.clientSyncId, errMsg);
          }
        }

        if (totalSynced > 0 && totalFailed === 0) {
          toast.success(`Đã đồng bộ thành công ${totalSynced} chỉ số điện.`);
        } else if (totalSynced > 0 && totalFailed > 0) {
          toast.warning(
            `Đã đồng bộ ${totalSynced} chỉ số điện, còn ${totalFailed} bản ghi cần kiểm tra lại.`
          );
        } else if (totalFailed > 0) {
          toast.error(`Có ${totalFailed} chỉ số điện đồng bộ thất bại. Vui lòng kiểm tra lại.`);
        }

        if (abnormalMessages.length > 0) {
          toast.warning(`Phát hiện bất thường: ${abnormalMessages.join("; ")}`);
        }

        await loadSheet();
      } catch (error) {
        if (isNetworkFailure(error)) {
          toast.error("Mất kết nối trong lúc đồng bộ. Dữ liệu vẫn được giữ an toàn trên thiết bị.");
        } else if (axios.isAxiosError<ApiResponse<null>>(error)) {
          toast.error(error.response?.data?.message || "Đồng bộ chỉ số điện thất bại.");
        } else {
          toast.error("Đồng bộ chỉ số điện thất bại.");
        }
      } finally {
        syncingRef.current = false;
        setSyncingQueue(false);
      }
    },
    [loadSheet]
  );

  React.useEffect(() => {
    const handleOnline = () => {
      setIsOnline(true);
      void syncPendingQueue(true);
    };
    const handleOffline = () => {
      setIsOnline(false);
      toast.warning("Đã chuyển sang chế độ ngoại tuyến. Chỉ số điện sẽ được lưu tạm trên thiết bị.");
    };

    window.addEventListener("online", handleOnline);
    window.addEventListener("offline", handleOffline);
    return () => {
      window.removeEventListener("online", handleOnline);
      window.removeEventListener("offline", handleOffline);
    };
  }, [syncPendingQueue]);

  React.useEffect(() => {
    if (!billingMonth) return;
    if (buildings.length > 0 && !selectedBuildingId) return;
    void loadSheet();
  }, [billingMonth, selectedBuildingId, buildings.length, loadSheet]);

  const updateDraft = (roomId: string, patch: Partial<RowDraft>) => {
    setDrafts((prev) => {
      const current = prev[roomId] ?? {
        oldIndexInput: "0",
        newIndexInput: "",
        photoFile: null,
        dirty: false,
      };
      return {
        ...prev,
        [roomId]: {
          ...current,
          ...patch,
          dirty: true,
        },
      };
    });
  };

  const triggerPhotoPicker = (roomId: string) => {
    photoTargetRoomIdRef.current = roomId;
    photoInputRef.current?.click();
  };

  const handlePhotoInputChange = (event: React.ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    event.target.value = "";
    const roomId = photoTargetRoomIdRef.current;
    if (!file || !roomId) return;

    const lowerName = file.name.toLowerCase();
    const validExt =
      lowerName.endsWith(".jpg") ||
      lowerName.endsWith(".jpeg") ||
      lowerName.endsWith(".png") ||
      lowerName.endsWith(".webp");
    if (!validExt) {
      toast.error("Chỉ chấp nhận ảnh định dạng JPG, PNG hoặc WebP.");
      return;
    }
    if (file.size > 5 * 1024 * 1024) {
      toast.error("Ảnh công tơ vượt quá giới hạn tối đa 5MB.");
      return;
    }

    updateDraft(roomId, { photoFile: file });
    toast.success(`Đã chọn ảnh công tơ: ${file.name}`);
  };

  const saveSingleRoom = async (row: ElectricityRoomReadingRow, silentReload = false) => {
    if (!sheet || row.isLockedByInvoice) return false;
    const draft = drafts[row.roomId];
    if (!draft || draft.newIndexInput.trim() === "") {
      toast.error(`Vui lòng nhập chỉ số mới cho phòng ${row.roomNumber}.`);
      return false;
    }

    const parsedNew = Number(draft.newIndexInput);
    const effectiveOld = !row.hasPreviousReading
      ? Number(draft.oldIndexInput || "0")
      : row.oldIndex;

    if (!Number.isInteger(parsedNew) || parsedNew < 0) {
      toast.error(`Chỉ số mới của phòng ${row.roomNumber} phải là số nguyên không âm.`);
      return false;
    }
    if (!Number.isInteger(effectiveOld) || effectiveOld < 0) {
      toast.error(`Chỉ số cũ của phòng ${row.roomNumber} phải là số nguyên không âm.`);
      return false;
    }
    if (parsedNew < effectiveOld) {
      toast.error(
        `Phòng ${row.roomNumber}: Chỉ số mới không được nhỏ hơn chỉ số cũ.`
      );
      return false;
    }

    const payload = {
      roomId: row.roomId,
      billingMonth: sheet.billingMonth,
      newIndex: parsedNew,
      oldIndexOverride: !row.hasPreviousReading ? effectiveOld : null,
    };

    const queueOffline = async () => {
      await upsertPendingElectricityReading({
        buildingId: sheet.buildingId,
        roomId: row.roomId,
        roomNumber: row.roomNumber,
        month: sheet.billingMonth,
        oldIndex: effectiveOld,
        oldIndexOverride: !row.hasPreviousReading ? effectiveOld : null,
        newIndex: parsedNew,
        photoBlob: draft.photoFile ?? undefined,
        photoName: draft.photoFile?.name,
        recordedAt: new Date().toISOString(),
      });
      setDrafts((prev) => {
        const cur = prev[row.roomId];
        if (!cur) return prev;
        return {
          ...prev,
          [row.roomId]: { ...cur, photoFile: null, dirty: false },
        };
      });
      if (!silentReload) {
        toast.info(`Đã lưu tạm chỉ số phòng ${row.roomNumber}. Sẽ tự đồng bộ khi có mạng.`);
      }
      return true;
    };

    setSavingRoomId(row.roomId);
    try {
      if (!isOnline) {
        return await queueOffline();
      }

      const res = draft.photoFile
        ? await electricityApi.upsertWithPhoto(payload, draft.photoFile)
        : await electricityApi.upsert(payload);

      if (res.success && res.data) {
        const pendingItem = pendingByRoomMonth.get(`${row.roomId}::${sheet.billingMonth}`);
        if (pendingItem) {
          await removePendingByClientSyncIds([pendingItem.clientSyncId]);
        }

        if (!silentReload) {
          if (res.data.isAbnormal && res.data.abnormalWarningMessage) {
            toast.warning(res.data.abnormalWarningMessage);
          } else {
            toast.success(
              res.message || `Đã lưu chỉ số điện phòng ${row.roomNumber}.`
            );
          }
          await loadSheet();
        }
        return true;
      }
      return false;
    } catch (error) {
      if (isNetworkFailure(error)) {
        setIsOnline(false);
        return await queueOffline();
      }

      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(
          error.response?.data?.message ||
            `Không thể lưu chỉ số điện phòng ${row.roomNumber}.`
        );
      } else {
        toast.error(`Không thể lưu chỉ số điện phòng ${row.roomNumber}.`);
      }
      return false;
    } finally {
      setSavingRoomId(null);
    }
  };

  const dirtyRows = React.useMemo(() => {
    if (!sheet) return [];
    return sheet.rooms.filter((row) => {
      if (row.isLockedByInvoice) return false;
      const d = drafts[row.roomId];
      return Boolean(d?.dirty && d.newIndexInput.trim() !== "");
    });
  }, [sheet, drafts]);

  const handleSaveAllDirty = async () => {
    if (dirtyRows.length === 0) return;
    setSavingAll(true);
    let successCount = 0;
    try {
      for (const row of dirtyRows) {
        const ok = await saveSingleRoom(row, true);
        if (ok) successCount++;
      }
      if (successCount > 0) {
        if (!isOnline) {
          toast.info(`Đã lưu tạm ${successCount} phòng trên thiết bị. Sẽ tự đồng bộ khi có mạng.`);
        } else {
          toast.success(`Đã lưu chỉ số điện cho ${successCount}/${dirtyRows.length} phòng.`);
          await loadSheet();
        }
      }
    } finally {
      setSavingAll(false);
    }
  };

  const handleViewMeterPhoto = async (readingId: string, roomNumber: string) => {
    setOpeningPhotoId(readingId);
    try {
      const res = await electricityApi.getPhotoUrl(readingId);
      if (res.success && res.data?.signedPhotoUrl) {
        setPreviewFiles([
          {
            id: readingId,
            url: resolveMediaUrl(res.data.signedPhotoUrl),
            title: `Công tơ điện Phòng ${roomNumber} · ${res.data.billingMonth}`,
            type: "image",
          },
        ]);
        setPreviewOpen(true);
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể mở ảnh công tơ.");
      } else {
        toast.error("Không thể mở ảnh công tơ.");
      }
    } finally {
      setOpeningPhotoId(null);
    }
  };

  const filteredRooms = React.useMemo(() => {
    if (!sheet) return [];
    const kw = searchKeyword.trim().toLowerCase();
    return sheet.rooms.filter((room) => {
      if (onlyOccupied && room.roomStatus !== "OCCUPIED") return false;
      if (!kw) return true;
      return (
        room.roomNumber.toLowerCase().includes(kw) ||
        (room.representativeName?.toLowerCase().includes(kw) ?? false)
      );
    });
  }, [sheet, searchKeyword, onlyOccupied]);

  const unitPrice = sheet?.unitPricePerKwh ?? 3500;
  const pendingCount = pendingReadings?.length ?? 0;

  return (
    <AppShell title="Ghi chỉ số điện">
      <div className="space-y-5">
        {/* Header */}
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
          <div className="flex flex-wrap items-center gap-2.5">
            <h1 className="text-2xl font-bold tracking-tight text-foreground">
              Ghi chỉ số điện
            </h1>
            {!isOnline && (
              <Badge variant="warning" className="gap-1">
                <WifiOff className="h-3.5 w-3.5" />
                Đang ngoại tuyến
              </Badge>
            )}
          </div>
          <div className="flex flex-wrap items-center gap-2">
            {isOwner && (
              <Button
                type="button"
                variant="outline"
                onClick={openPriceDialog}
                className="min-h-[44px] gap-1.5 text-xs"
              >
                <SlidersHorizontal className="h-4 w-4" />
                Đơn giá dịch vụ
              </Button>
            )}
            <Button
              type="button"
              variant="outline"
              size="icon"
              aria-label="Làm mới bảng chỉ số điện"
              onClick={() => void loadSheet()}
              disabled={loading}
              className="h-11 w-11"
            >
              <RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} />
            </Button>
            {dirtyRows.length > 0 && (
              <Button
                type="button"
                disabled={savingAll}
                onClick={() => void handleSaveAllDirty()}
                className="min-h-[44px] gap-1.5"
              >
                {savingAll ? (
                  <Loader2 className="h-4 w-4 animate-spin" />
                ) : (
                  <Save className="h-4 w-4" />
                )}
                Lưu {dirtyRows.length} phòng đã sửa
              </Button>
            )}
          </div>
        </div>

        {/* Thanh nhắc bản ghi ngoại tuyến chờ đồng bộ */}
        {(!isOnline || pendingCount > 0 || loadedFromCache) && (
          <section
            aria-label="Trạng thái đồng bộ chỉ số điện"
            className={`rounded-xl border px-4 py-3 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3 text-xs ${
              !isOnline
                ? "border-amber-300 bg-amber-50/80"
                : "border-primary/30 bg-primary/5"
            }`}
          >
            <div className="flex items-center gap-2.5">
              <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-background border border-border shrink-0">
                {!isOnline ? (
                  <CloudOff className="h-4 w-4 text-amber-600" />
                ) : (
                  <CloudUpload className="h-4 w-4 text-primary" />
                )}
              </div>
              <div className="space-y-0.5">
                <div className="font-semibold text-sm text-foreground">
                  {pendingCount > 0
                    ? `${pendingCount} chỉ số điện đang chờ đồng bộ`
                    : "Đang làm việc bằng dữ liệu lưu tạm trên thiết bị"}
                </div>
                {!isOnline && (
                  <div className="text-muted-foreground">
                    Hệ thống sẽ tự động đồng bộ ngay khi thiết bị có kết nối mạng trở lại.
                  </div>
                )}
              </div>
            </div>

            {pendingCount > 0 && (
              <Button
                type="button"
                size="sm"
                disabled={!isOnline || syncingQueue}
                onClick={() => void syncPendingQueue(false)}
                className="min-h-[38px] gap-1.5 shrink-0"
              >
                {syncingQueue ? (
                  <Loader2 className="h-4 w-4 animate-spin" />
                ) : (
                  <CloudUpload className="h-4 w-4" />
                )}
                {syncingQueue ? "Đang đồng bộ..." : "Đồng bộ ngay"}
              </Button>
            )}
          </section>
        )}

        {/* KPI Strip */}
        <div className="grid grid-cols-2 lg:grid-cols-4 gap-3">
          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-primary/10 text-primary shrink-0">
              <CheckCircle2 className="h-5 w-5" />
            </div>
            <div>
              <div className="text-xs text-muted-foreground">Đã ghi chỉ số</div>
              <div className="text-xl font-bold tabular-nums">
                {sheet ? `${sheet.recordedRoomsCount}/${sheet.totalRooms}` : "0/0"}
              </div>
            </div>
          </div>

          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-sky-500/10 text-sky-600 shrink-0">
              <Zap className="h-5 w-5" />
            </div>
            <div>
              <div className="text-xs text-muted-foreground">Tổng tiêu thụ</div>
              <div className="text-xl font-bold tabular-nums">
                {sheet ? `${sheet.totalUsageKwh.toLocaleString("vi-VN")} kWh` : "0 kWh"}
              </div>
            </div>
          </div>

          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-emerald-500/10 text-emerald-600 shrink-0">
              <Gauge className="h-5 w-5" />
            </div>
            <div>
              <div className="text-xs text-muted-foreground">Tổng tiền điện</div>
              <div className="text-xl font-bold tabular-nums">
                {formatVND(sheet?.totalEstimatedAmount ?? 0)}
              </div>
            </div>
          </div>

          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-amber-500/10 text-amber-600 shrink-0">
              <AlertTriangle className="h-5 w-5" />
            </div>
            <div>
              <div className="text-xs text-muted-foreground">Tăng bất thường</div>
              <div className="text-xl font-bold tabular-nums text-amber-600">
                {sheet?.abnormalRoomsCount ?? 0}
              </div>
            </div>
          </div>
        </div>

        {/* Bộ lọc Dãy & Tháng */}
        <div className="rounded-xl border border-border bg-card p-3.5 space-y-3">
          <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
            <div className="space-y-1">
              <label htmlFor="elec-building" className="text-xs font-medium text-muted-foreground">
                Dãy trọ
              </label>
              <select
                id="elec-building"
                value={selectedBuildingId}
                onChange={(e) => setSelectedBuildingId(e.target.value)}
                className="w-full h-10 rounded-lg border border-input bg-background px-3 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
              >
                {buildings.map((b) => (
                  <option key={b.id} value={b.id}>
                    {b.name}
                  </option>
                ))}
              </select>
            </div>

            <div className="space-y-1">
              <label htmlFor="elec-month" className="text-xs font-medium text-muted-foreground">
                Kỳ tháng chốt
              </label>
              <Input
                id="elec-month"
                type="month"
                value={billingMonth}
                onChange={(e) => setBillingMonth(e.target.value)}
                className="h-10 text-sm tabular-nums"
              />
            </div>

            <div className="space-y-1">
              <label htmlFor="elec-search" className="text-xs font-medium text-muted-foreground">
                Tìm phòng hoặc khách thuê
              </label>
              <div className="relative">
                <Search className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
                <Input
                  id="elec-search"
                  value={searchKeyword}
                  onChange={(e) => setSearchKeyword(e.target.value)}
                  placeholder="Số phòng, tên khách..."
                  className="pl-9 h-10 text-sm"
                />
              </div>
            </div>
          </div>

          <div className="flex flex-wrap items-center justify-between gap-2 pt-1 text-xs">
            <label className="inline-flex items-center gap-2 font-medium text-foreground cursor-pointer select-none">
              <input
                type="checkbox"
                checked={onlyOccupied}
                onChange={(e) => setOnlyOccupied(e.target.checked)}
                className="h-4 w-4 rounded border-input accent-primary"
              />
              <span>Chỉ hiện phòng đang thuê</span>
            </label>
            <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-muted-foreground tabular-nums">
              <span>
                Điện: <strong className="text-foreground">{formatVND(unitPrice)}/kWh</strong>
              </span>
              {utilityPrices && (
                <>
                  <span>
                    Nước: <strong className="text-foreground">{formatVND(utilityPrices.waterUnitPricePerPerson)}/người</strong>
                  </span>
                  <span>
                    Internet: <strong className="text-foreground">{formatVND(utilityPrices.internetUnitPricePerPerson)}/người</strong>
                  </span>
                  <span>
                    Rác: <strong className="text-foreground">{formatVND(utilityPrices.wasteUnitPricePerRoom)}/phòng</strong>
                  </span>
                  <span>
                    Xe: <strong className="text-foreground">{formatVND(utilityPrices.parkingUnitPricePerVehicle)}/xe</strong>
                  </span>
                </>
              )}
            </div>
          </div>
        </div>

        {/* Bảng nhập chỉ số */}
        {loading ? (
          <div className="rounded-xl border border-border bg-card py-16 flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
            <Loader2 className="h-6 w-6 animate-spin text-primary" />
            Đang tải bảng chỉ số điện...
          </div>
        ) : !sheet || filteredRooms.length === 0 ? (
          <div className="rounded-xl border border-dashed border-border bg-card py-14 text-center space-y-2 px-4">
            <Zap className="h-9 w-9 mx-auto text-muted-foreground/70" />
            <p className="text-sm font-semibold text-foreground">Không có phòng phù hợp</p>
          </div>
        ) : (
          <>
            {/* Desktop Table */}
            <div className="hidden md:block rounded-xl border border-border bg-card overflow-hidden">
              <div className="overflow-x-auto">
                <table className="w-full text-sm">
                  <thead>
                    <tr className="border-b border-border bg-muted/40 text-left text-xs font-semibold text-muted-foreground">
                      <th className="px-4 py-3">Phòng &amp; Khách thuê</th>
                      <th className="px-4 py-3">Chỉ số cũ</th>
                      <th className="px-4 py-3">Chỉ số mới</th>
                      <th className="px-4 py-3">Tiêu thụ</th>
                      <th className="px-4 py-3">Thành tiền</th>
                      <th className="px-4 py-3">Công tơ</th>
                      <th className="px-4 py-3 text-right">Thao tác</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border">
                    {filteredRooms.map((row) => {
                      const draft = drafts[row.roomId];
                      const preview = computeRowPreview(row, draft, unitPrice);
                      const isRowSaving = savingRoomId === row.roomId;
                      const pendingItem = sheet
                        ? pendingByRoomMonth.get(`${row.roomId}::${sheet.billingMonth}`)
                        : undefined;

                      return (
                        <tr
                          key={row.roomId}
                          className={`transition-colors ${
                            preview.isAbnormal
                              ? "bg-amber-50/55"
                              : "hover:bg-muted/25"
                          }`}
                        >
                          <td className="px-4 py-3">
                            <div className="flex flex-wrap items-center gap-1.5">
                              <span className="font-bold text-foreground">Phòng {row.roomNumber}</span>
                              {row.isLockedByInvoice && (
                                <Badge variant="outline" className="gap-1 text-[11px]">
                                  <Lock className="h-3 w-3" />
                                  Đã chốt HĐ
                                </Badge>
                              )}
                              {pendingItem?.syncStatus === "PENDING" && (
                                <Badge variant="warning" className="gap-1 text-[11px]">
                                  <CloudUpload className="h-3 w-3" />
                                  Chờ đồng bộ
                                </Badge>
                              )}
                              {pendingItem?.syncStatus === "FAILED" && (
                                <Badge variant="destructive" className="text-[11px]">
                                  Đồng bộ lỗi
                                </Badge>
                              )}
                            </div>
                            <div className="text-xs text-muted-foreground mt-0.5">
                              {row.representativeName || row.roomStatusLabel}
                            </div>
                            {pendingItem?.syncStatus === "FAILED" && pendingItem.errorMessage && (
                              <div className="text-[11px] text-rose-600 mt-0.5">
                                {pendingItem.errorMessage}
                              </div>
                            )}
                          </td>

                          <td className="px-4 py-3 tabular-nums">
                            {row.hasPreviousReading || row.isLockedByInvoice ? (
                              <span className="font-mono font-semibold text-foreground">
                                {row.oldIndex}
                              </span>
                            ) : (
                              <Input
                                type="number"
                                min={0}
                                value={draft?.oldIndexInput ?? String(row.oldIndex)}
                                onChange={(e) =>
                                  updateDraft(row.roomId, { oldIndexInput: e.target.value })
                                }
                                aria-label={`Chỉ số cũ phòng ${row.roomNumber}`}
                                className="w-24 h-9 text-sm font-mono tabular-nums"
                              />
                            )}
                          </td>

                          <td className="px-4 py-3">
                            <Input
                              type="number"
                              min={0}
                              disabled={row.isLockedByInvoice}
                              value={draft?.newIndexInput ?? ""}
                              onChange={(e) =>
                                updateDraft(row.roomId, { newIndexInput: e.target.value })
                              }
                              placeholder="Nhập số..."
                              aria-label={`Chỉ số mới phòng ${row.roomNumber}`}
                              className={`w-28 h-9 text-sm font-mono tabular-nums ${
                                preview.invalid ? "border-rose-500 focus-visible:ring-rose-500" : ""
                              }`}
                            />
                            {preview.invalid && (
                              <div className="text-[11px] text-rose-600 mt-1">
                                Nhỏ hơn chỉ số cũ
                              </div>
                            )}
                          </td>

                          <td className="px-4 py-3 tabular-nums">
                            {preview.hasValue && !preview.invalid ? (
                              <div className="space-y-1">
                                <div className="font-bold text-foreground">
                                  {preview.usageKwh} kWh
                                </div>
                                {preview.isAbnormal && (
                                  <Badge variant="warning" className="gap-1 text-[11px]">
                                    <AlertTriangle className="h-3 w-3" />
                                    {preview.abnormalPercentage}% TB
                                  </Badge>
                                )}
                                {!preview.isAbnormal && row.avgUsageLast3MonthsKwh !== null && (
                                  <div className="text-[11px] text-muted-foreground">
                                    TB: {row.avgUsageLast3MonthsKwh} kWh
                                  </div>
                                )}
                              </div>
                            ) : (
                              <span className="text-xs text-muted-foreground">—</span>
                            )}
                          </td>

                          <td className="px-4 py-3 tabular-nums font-semibold text-foreground">
                            {preview.hasValue && !preview.invalid
                              ? formatVND(preview.estimatedAmount)
                              : "—"}
                          </td>

                          <td className="px-4 py-3">
                            <div className="flex items-center gap-1.5">
                              {!row.isLockedByInvoice && (
                                <Button
                                  type="button"
                                  variant="outline"
                                  size="sm"
                                  onClick={() => triggerPhotoPicker(row.roomId)}
                                  className="h-8 gap-1 text-xs"
                                >
                                  <Camera className="h-3.5 w-3.5" />
                                  {draft?.photoFile ? "Đã chọn" : "Ảnh"}
                                </Button>
                              )}
                              {row.currentReading?.hasMeterPhoto && (
                                <Button
                                  type="button"
                                  variant="outline"
                                  size="sm"
                                  disabled={openingPhotoId === row.currentReading.id}
                                  onClick={() =>
                                    void handleViewMeterPhoto(
                                      row.currentReading!.id,
                                      row.roomNumber
                                    )
                                  }
                                  className="h-8 gap-1 text-xs"
                                >
                                  {openingPhotoId === row.currentReading.id ? (
                                    <Loader2 className="h-3.5 w-3.5 animate-spin" />
                                  ) : (
                                    <Eye className="h-3.5 w-3.5" />
                                  )}
                                  Xem
                                </Button>
                              )}
                            </div>
                          </td>

                          <td className="px-4 py-3 text-right">
                            <div className="flex items-center justify-end gap-1.5">
                              <Button
                                type="button"
                                size="sm"
                                variant="outline"
                                onClick={() =>
                                  setHistoryTargetRoom({
                                    roomId: row.roomId,
                                    roomNumber: row.roomNumber,
                                  })
                                }
                                className="h-8 gap-1 text-xs"
                              >
                                <BarChart3 className="h-3.5 w-3.5" />
                                Lịch sử
                              </Button>
                              <Button
                                type="button"
                                size="sm"
                                variant={draft?.dirty ? "default" : "outline"}
                                disabled={
                                  row.isLockedByInvoice ||
                                  isRowSaving ||
                                  savingAll ||
                                  !preview.hasValue ||
                                  preview.invalid
                                }
                                onClick={() => void saveSingleRoom(row)}
                                className="h-8 gap-1 text-xs"
                              >
                                {isRowSaving ? (
                                  <Loader2 className="h-3.5 w-3.5 animate-spin" />
                                ) : (
                                  <Save className="h-3.5 w-3.5" />
                                )}
                                Lưu
                              </Button>
                            </div>
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            </div>

            {/* Mobile Cards (360px+) */}
            <div className="md:hidden space-y-3">
              {filteredRooms.map((row) => {
                const draft = drafts[row.roomId];
                const preview = computeRowPreview(row, draft, unitPrice);
                const isRowSaving = savingRoomId === row.roomId;
                const pendingItem = sheet
                  ? pendingByRoomMonth.get(`${row.roomId}::${sheet.billingMonth}`)
                  : undefined;

                return (
                  <div
                    key={row.roomId}
                    className={`rounded-xl border p-4 space-y-3 ${
                      preview.isAbnormal
                        ? "border-amber-300 bg-amber-50/60"
                        : "border-border bg-card"
                    }`}
                  >
                    <div className="flex items-start justify-between gap-2">
                      <div>
                        <h3 className="font-bold text-base text-foreground">
                          Phòng {row.roomNumber}
                        </h3>
                        <p className="text-xs text-muted-foreground">
                          {row.representativeName || row.roomStatusLabel}
                        </p>
                      </div>
                      {row.isLockedByInvoice ? (
                        <Badge variant="outline" className="gap-1">
                          <Lock className="h-3 w-3" />
                          Đã chốt HĐ
                        </Badge>
                      ) : pendingItem?.syncStatus === "FAILED" ? (
                        <Badge variant="destructive">Đồng bộ lỗi</Badge>
                      ) : pendingItem?.syncStatus === "PENDING" ? (
                        <Badge variant="warning" className="gap-1">
                          <CloudUpload className="h-3 w-3" />
                          Chờ đồng bộ
                        </Badge>
                      ) : preview.isAbnormal ? (
                        <Badge variant="warning" className="gap-1">
                          <AlertTriangle className="h-3 w-3" />
                          {preview.abnormalPercentage}% TB
                        </Badge>
                      ) : row.currentReading ? (
                        <Badge variant="success">Đã ghi</Badge>
                      ) : (
                        <Badge variant="outline">Chưa ghi</Badge>
                      )}
                    </div>

                    {pendingItem?.syncStatus === "FAILED" && pendingItem.errorMessage && (
                      <div className="text-xs text-rose-600">
                        {pendingItem.errorMessage}
                      </div>
                    )}

                    <div className="grid grid-cols-2 gap-3">
                      <div className="space-y-1">
                        <span className="text-xs text-muted-foreground">Chỉ số cũ</span>
                        {row.hasPreviousReading || row.isLockedByInvoice ? (
                          <div className="h-10 rounded-lg border border-border bg-muted/40 px-3 flex items-center font-mono text-sm font-semibold tabular-nums">
                            {row.oldIndex}
                          </div>
                        ) : (
                          <Input
                            type="number"
                            min={0}
                            value={draft?.oldIndexInput ?? String(row.oldIndex)}
                            onChange={(e) =>
                              updateDraft(row.roomId, { oldIndexInput: e.target.value })
                            }
                            className="h-10 font-mono tabular-nums"
                          />
                        )}
                      </div>

                      <div className="space-y-1">
                        <span className="text-xs text-muted-foreground">Chỉ số mới</span>
                        <Input
                          type="number"
                          min={0}
                          disabled={row.isLockedByInvoice}
                          value={draft?.newIndexInput ?? ""}
                          onChange={(e) =>
                            updateDraft(row.roomId, { newIndexInput: e.target.value })
                          }
                          placeholder="Nhập số..."
                          className={`h-10 font-mono tabular-nums ${
                            preview.invalid ? "border-rose-500" : ""
                          }`}
                        />
                      </div>
                    </div>

                    {preview.invalid && (
                      <div className="text-xs text-rose-600">
                        Chỉ số mới không được nhỏ hơn chỉ số cũ.
                      </div>
                    )}

                    <div className="flex items-center justify-between pt-2 border-t border-border text-xs tabular-nums">
                      <span className="text-muted-foreground">
                        Tiêu thụ:{" "}
                        <strong className="text-foreground">
                          {preview.hasValue && !preview.invalid ? `${preview.usageKwh} kWh` : "—"}
                        </strong>
                      </span>
                      <span className="font-bold text-sm text-primary">
                        {preview.hasValue && !preview.invalid
                          ? formatVND(preview.estimatedAmount)
                          : "—"}
                      </span>
                    </div>

                    <div className="flex flex-wrap items-center gap-2 pt-1">
                      <Button
                        type="button"
                        variant="outline"
                        onClick={() =>
                          setHistoryTargetRoom({
                            roomId: row.roomId,
                            roomNumber: row.roomNumber,
                          })
                        }
                        className="min-h-[42px] gap-1.5 text-xs"
                      >
                        <BarChart3 className="h-4 w-4" />
                        Lịch sử
                      </Button>
                      {!row.isLockedByInvoice && (
                        <Button
                          type="button"
                          variant="outline"
                          onClick={() => triggerPhotoPicker(row.roomId)}
                          className="min-h-[42px] gap-1.5 text-xs flex-1"
                        >
                          <Camera className="h-4 w-4" />
                          {draft?.photoFile ? "Đổi ảnh" : "Chụp / chọn ảnh"}
                        </Button>
                      )}
                      {row.currentReading?.hasMeterPhoto && (
                        <Button
                          type="button"
                          variant="outline"
                          disabled={openingPhotoId === row.currentReading.id}
                          onClick={() =>
                            void handleViewMeterPhoto(
                              row.currentReading!.id,
                              row.roomNumber
                            )
                          }
                          className="min-h-[42px] gap-1.5 text-xs"
                        >
                          <Eye className="h-4 w-4" />
                          Xem ảnh
                        </Button>
                      )}
                      <Button
                        type="button"
                        disabled={
                          row.isLockedByInvoice ||
                          isRowSaving ||
                          savingAll ||
                          !preview.hasValue ||
                          preview.invalid
                        }
                        onClick={() => void saveSingleRoom(row)}
                        className="min-h-[42px] gap-1.5 text-xs flex-1"
                      >
                        {isRowSaving ? (
                          <Loader2 className="h-4 w-4 animate-spin" />
                        ) : (
                          <Save className="h-4 w-4" />
                        )}
                        Lưu chỉ số
                      </Button>
                    </div>
                  </div>
                );
              })}
            </div>
          </>
        )}
      </div>

      {/* Input ẩn chọn ảnh công tơ */}
      <input
        ref={photoInputRef}
        type="file"
        accept="image/jpeg,image/png,image/webp,.jpg,.jpeg,.png,.webp"
        onChange={handlePhotoInputChange}
        className="hidden"
      />

      {/* Xem trực tiếp ảnh công tơ qua Signed URL */}
      <FilePreviewModal
        open={previewOpen}
        onOpenChange={setPreviewOpen}
        files={previewFiles}
        initialIndex={0}
      />

      {/* Dialog Cấu hình Đơn giá Dịch vụ dành cho Chủ nhà */}
      <Dialog open={priceDialogOpen} onOpenChange={setPriceDialogOpen}>
        <DialogContent className="sm:max-w-lg max-h-[92vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle>Đơn giá dịch vụ</DialogTitle>
            <DialogDescription className="sr-only">
              Điều chỉnh đơn giá điện, nước, Internet, thu gom rác và giữ xe máy
            </DialogDescription>
          </DialogHeader>

          <form onSubmit={handleSaveUtilityPrices} className="space-y-4">
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3.5">
              <div className="space-y-1.5">
                <label htmlFor="price-elec" className="text-sm font-medium text-foreground">
                  Đơn giá điện · VNĐ/kWh *
                </label>
                <Input
                  id="price-elec"
                  type="text"
                  inputMode="numeric"
                  required
                  value={priceElectricity}
                  onChange={(e) => setPriceElectricity(formatVNDInput(e.target.value))}
                  placeholder="3.500"
                  className="tabular-nums font-mono"
                />
              </div>

              <div className="space-y-1.5">
                <label htmlFor="price-water" className="text-sm font-medium text-foreground">
                  Đơn giá nước · VNĐ/người *
                </label>
                <Input
                  id="price-water"
                  type="text"
                  inputMode="numeric"
                  required
                  value={priceWater}
                  onChange={(e) => setPriceWater(formatVNDInput(e.target.value))}
                  placeholder="100.000"
                  className="tabular-nums font-mono"
                />
              </div>

              <div className="space-y-1.5">
                <label htmlFor="price-internet" className="text-sm font-medium text-foreground">
                  Internet · VNĐ/người *
                </label>
                <Input
                  id="price-internet"
                  type="text"
                  inputMode="numeric"
                  required
                  value={priceInternet}
                  onChange={(e) => setPriceInternet(formatVNDInput(e.target.value))}
                  placeholder="50.000"
                  className="tabular-nums font-mono"
                />
              </div>

              <div className="space-y-1.5">
                <label htmlFor="price-waste" className="text-sm font-medium text-foreground">
                  Thu gom rác · VNĐ/phòng *
                </label>
                <Input
                  id="price-waste"
                  type="text"
                  inputMode="numeric"
                  required
                  value={priceWaste}
                  onChange={(e) => setPriceWaste(formatVNDInput(e.target.value))}
                  placeholder="20.000"
                  className="tabular-nums font-mono"
                />
              </div>

              <div className="space-y-1.5 sm:col-span-2">
                <label htmlFor="price-parking" className="text-sm font-medium text-foreground">
                  Giữ xe máy · VNĐ/xe *
                </label>
                <Input
                  id="price-parking"
                  type="text"
                  inputMode="numeric"
                  required
                  value={priceParking}
                  onChange={(e) => setPriceParking(formatVNDInput(e.target.value))}
                  placeholder="100.000"
                  className="tabular-nums font-mono"
                />
              </div>
            </div>

            <div className="rounded-xl border border-border bg-muted/30 p-3 text-xs space-y-1.5 tabular-nums">
              <div className="font-semibold text-foreground">Ví dụ áp dụng · Phòng đôi 2 người · 100 kWh · 2 xe</div>
              <div className="flex items-center justify-between text-muted-foreground">
                <span>Tổng dịch vụ dự kiến</span>
                <strong className="text-sm text-primary">
                  {formatVND(
                    Math.max(0, parseVNDInput(priceElectricity) || 0) * 100 +
                      Math.max(0, parseVNDInput(priceWater) || 0) * 2 +
                      Math.max(0, parseVNDInput(priceInternet) || 0) * 2 +
                      Math.max(0, parseVNDInput(priceWaste) || 0) +
                      Math.max(0, parseVNDInput(priceParking) || 0) * 2
                  )}
                </strong>
              </div>
            </div>

            <DialogFooter className="gap-2 pt-1">
              <Button
                type="button"
                variant="outline"
                onClick={() => setPriceDialogOpen(false)}
                className="min-h-[42px]"
              >
                Hủy
              </Button>
              <Button
                type="submit"
                disabled={savingPrices}
                className="min-h-[42px] gap-1.5"
              >
                {savingPrices && <Loader2 className="h-4 w-4 animate-spin" />}
                Lưu đơn giá
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>

      {/* Dialog Lịch sử Tiêu thụ Điện 12 Tháng & Dự toán Dịch vụ */}
      <Dialog
        open={Boolean(historyTargetRoom)}
        onOpenChange={(open) => {
          if (!open) setHistoryTargetRoom(null);
        }}
      >
        <DialogContent className="sm:max-w-2xl max-h-[92vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle>
              {historyTargetRoom
                ? `Lịch sử điện & dịch vụ · Phòng ${historyTargetRoom.roomNumber}`
                : "Lịch sử điện"}
            </DialogTitle>
            <DialogDescription className="sr-only">
              Biểu đồ tiêu thụ điện 12 tháng và dự toán chi phí dịch vụ của phòng
            </DialogDescription>
          </DialogHeader>

          {historyTargetRoom && (
            <RoomElectricityHistoryPanel
              roomId={historyTargetRoom.roomId}
              billingMonth={sheet?.billingMonth}
            />
          )}
        </DialogContent>
      </Dialog>
    </AppShell>
  );
}

export default function ElectricityPage() {
  return (
    <RoleGuard allowedRoles={["OWNER", "MANAGER"]}>
      <ElectricityContent />
    </RoleGuard>
  );
}
