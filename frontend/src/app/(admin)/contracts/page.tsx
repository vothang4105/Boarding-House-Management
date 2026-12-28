"use client";

import * as React from "react";
import Link from "next/link";
import axios from "axios";
import { toast } from "sonner";
import {
  AlertTriangle,
  ArrowRight,
  Ban,
  BellRing,
  Bike,
  Calendar,
  CheckCircle2,
  ChevronLeft,
  ChevronRight,
  Clock,
  Download,
  ExternalLink,
  Eye,
  FileCheck2,
  FileText,
  History,
  Loader2,
  Maximize2,
  PlayCircle,
  Plus,
  RefreshCw,
  RotateCcw,
  Search,
  Trash2,
  Upload,
  UserPlus,
  Users,
} from "lucide-react";
import { AppShell } from "@/components/layout/AppShell";
import { RoleGuard } from "@/components/auth/RoleGuard";
import { ExpiringContractsBanner } from "@/components/contracts/ExpiringContractsBanner";
import { useAuth } from "@/providers/AuthProvider";
import {
  FilePreviewModal,
  type PreviewFileItem,
} from "@/components/common/FilePreviewModal";
import { PdfInlineViewer } from "@/components/common/PdfInlineViewer";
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
  contractsApi,
  resolveMediaUrl,
  roomsApi,
  tenantsApi,
} from "@/lib/api-client";
import { formatVND, formatVNDInput, parseVNDInput } from "@/lib/formatters";
import type {
  ApiResponse,
  BuildingItem,
  ContractDetail,
  ContractListItem,
  ContractStatusCode,
  CreateContractMemberInput,
  ExpiringContractSummary,
  PagedResponse,
  RoomItem,
  TenantListItem,
} from "@/types/api";

interface MemberDraftRow {
  localKey: string;
  fullName: string;
  identityNumber: string;
  phoneNumber: string;
  relationship: string;
}

function formatDateVN(isoDate?: string | null): string {
  if (!isoDate) return "—";
  const parts = isoDate.split("-");
  if (parts.length !== 3) return isoDate;
  return `${parts[2]}/${parts[1]}/${parts[0]}`;
}

function addMonthsToIsoDate(isoDate: string, months: number): string {
  const parts = isoDate.split("-").map(Number);
  if (parts.length !== 3 || parts.some(Number.isNaN)) return isoDate;
  const date = new Date(parts[0], parts[1] - 1, parts[2]);
  date.setMonth(date.getMonth() + months);
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, "0");
  const d = String(date.getDate()).padStart(2, "0");
  return `${y}-${m}-${d}`;
}

function addDaysToIsoDate(isoDate: string, days: number): string {
  const parts = isoDate.split("-").map(Number);
  if (parts.length !== 3 || parts.some(Number.isNaN)) return isoDate;
  const date = new Date(Date.UTC(parts[0], parts[1] - 1, parts[2] + days));
  const y = date.getUTCFullYear();
  const m = String(date.getUTCMonth() + 1).padStart(2, "0");
  const d = String(date.getUTCDate()).padStart(2, "0");
  return `${y}-${m}-${d}`;
}

function diffDaysIso(fromIso: string, toIso: string): number | null {
  if (!fromIso || !toIso) return null;
  const a = fromIso.split("-").map(Number);
  const b = toIso.split("-").map(Number);
  if (a.length !== 3 || b.length !== 3 || a.some(Number.isNaN) || b.some(Number.isNaN)) {
    return null;
  }
  const msA = Date.UTC(a[0], a[1] - 1, a[2]);
  const msB = Date.UTC(b[0], b[1] - 1, b[2]);
  return Math.round((msB - msA) / 86_400_000);
}

function normalizeVietnameseSearch(value?: string | null): string {
  if (!value) return "";
  return value
    .normalize("NFD")
    .replace(/[\u0300-\u036f]/g, "")
    .replace(/đ/g, "d")
    .replace(/Đ/g, "d")
    .toLowerCase()
    .trim();
}

function getTodayIsoLocal(): string {
  const now = new Date();
  const y = now.getFullYear();
  const m = String(now.getMonth() + 1).padStart(2, "0");
  const d = String(now.getDate()).padStart(2, "0");
  return `${y}-${m}-${d}`;
}

function getStatusBadgeVariant(status: ContractStatusCode) {
  switch (status) {
    case "ACTIVE":
      return "success" as const;
    case "DRAFT":
      return "warning" as const;
    case "EXPIRED":
      return "outline" as const;
    case "TERMINATED":
      return "destructive" as const;
  }
}

function ContractsContent() {
  const { user } = useAuth();
  const [pagedData, setPagedData] = React.useState<PagedResponse<ContractListItem> | null>(null);
  const [expiringContracts, setExpiringContracts] = React.useState<ExpiringContractSummary[]>([]);
  const [runningReminders, setRunningReminders] = React.useState(false);
  const [buildings, setBuildings] = React.useState<BuildingItem[]>([]);
  const [loading, setLoading] = React.useState(true);

  // Bộ lọc & phân trang
  const [searchInput, setSearchInput] = React.useState("");
  const [debouncedSearch, setDebouncedSearch] = React.useState("");
  const [selectedBuildingId, setSelectedBuildingId] = React.useState("");
  const [selectedStatus, setSelectedStatus] = React.useState<ContractStatusCode | "">("");
  const [page, setPage] = React.useState(1);
  const pageSize = 20;

  // Dialog lập hợp đồng mới
  const [createOpen, setCreateOpen] = React.useState(false);
  const [loadingOptions, setLoadingOptions] = React.useState(false);
  const [availableRooms, setAvailableRooms] = React.useState<RoomItem[]>([]);
  const [tenantOptions, setTenantOptions] = React.useState<TenantListItem[]>([]);
  const [tenantSearch, setTenantSearch] = React.useState("");

  const [roomId, setRoomId] = React.useState("");
  const [representativeTenantId, setRepresentativeTenantId] = React.useState("");
  const [startDate, setStartDate] = React.useState("");
  const [endDate, setEndDate] = React.useState("");
  const [monthlyRent, setMonthlyRent] = React.useState("");
  const [depositAmount, setDepositAmount] = React.useState("");
  const [vehicleCount, setVehicleCount] = React.useState("0");
  const [activateImmediately, setActivateImmediately] = React.useState(true);
  const [memberRows, setMemberRows] = React.useState<MemberDraftRow[]>([]);
  const [submitting, setSubmitting] = React.useState(false);

  // Dialog chi tiết hợp đồng
  const [detailOpen, setDetailOpen] = React.useState(false);
  const [detailLoading, setDetailLoading] = React.useState(false);
  const [selectedDetail, setSelectedDetail] = React.useState<ContractDetail | null>(null);
  const [activatingId, setActivatingId] = React.useState<string | null>(null);

  // Dialog gia hạn hợp đồng nối tiếp
  const [renewOpen, setRenewOpen] = React.useState(false);
  const [renewTarget, setRenewTarget] = React.useState<ContractDetail | null>(null);
  const [renewStartDate, setRenewStartDate] = React.useState("");
  const [renewEndDate, setRenewEndDate] = React.useState("");
  const [renewMonthlyRent, setRenewMonthlyRent] = React.useState("");
  const [renewDepositAmount, setRenewDepositAmount] = React.useState("");
  const [renewVehicleCount, setRenewVehicleCount] = React.useState("0");
  const [renewCopyMembers, setRenewCopyMembers] = React.useState(true);
  const [renewSubmitting, setRenewSubmitting] = React.useState(false);

  // Dialog chấm dứt hợp đồng trước hạn & quyết toán cọc
  const [terminateOpen, setTerminateOpen] = React.useState(false);
  const [terminateTarget, setTerminateTarget] = React.useState<ContractDetail | null>(null);
  const [terminateNoticeDate, setTerminateNoticeDate] = React.useState("");
  const [terminateActualEndDate, setTerminateActualEndDate] = React.useState("");
  const [terminateNextRoomStatus, setTerminateNextRoomStatus] = React.useState<"EMPTY" | "MAINTENANCE">("EMPTY");
  const [terminateReason, setTerminateReason] = React.useState("");
  const [terminateSubmitting, setTerminateSubmitting] = React.useState(false);

  // Upload & Hiển thị trực tiếp PDF hợp đồng ngay trong Chi tiết + tùy chọn toàn màn hình
  const [uploadingPdfId, setUploadingPdfId] = React.useState<string | null>(null);
  const [openingPdfId, setOpeningPdfId] = React.useState<string | null>(null);
  const [detailInlinePdfUrl, setDetailInlinePdfUrl] = React.useState<string | null>(null);
  const [detailInlinePdfLoading, setDetailInlinePdfLoading] = React.useState(false);
  const [previewOpen, setPreviewOpen] = React.useState(false);
  const [previewFiles, setPreviewFiles] = React.useState<PreviewFileItem[]>([]);
  const pdfInputRef = React.useRef<HTMLInputElement | null>(null);
  const pdfUploadTargetIdRef = React.useRef<string | null>(null);

  React.useEffect(() => {
    const timer = window.setTimeout(() => {
      setDebouncedSearch(searchInput);
      setPage(1);
    }, 300);
    return () => window.clearTimeout(timer);
  }, [searchInput]);

  React.useEffect(() => {
    let active = true;
    void buildingsApi
      .list()
      .then((res) => {
        if (active && res.success && res.data) {
          setBuildings(res.data);
        }
      })
      .catch(() => {
        // Bỏ qua lỗi phụ khi tải danh sách dãy lọc
      });
    return () => {
      active = false;
    };
  }, []);

  const loadExpiringContracts = React.useCallback(async () => {
    try {
      const res = await contractsApi.getExpiringSoon(30);
      if (res.success && res.data) {
        setExpiringContracts(res.data);
      }
    } catch {
      // Bỏ qua lỗi phụ khi tải danh sách hợp đồng sắp hết hạn
    }
  }, []);

  const loadContracts = React.useCallback(async () => {
    setLoading(true);
    try {
      const [res] = await Promise.all([
        contractsApi.list({
          buildingId: selectedBuildingId || undefined,
          status: selectedStatus,
          search: debouncedSearch,
          page,
          pageSize,
        }),
        loadExpiringContracts(),
      ]);

      if (res.success && res.data) {
        setPagedData(res.data);
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể tải danh sách hợp đồng.");
      } else {
        toast.error("Không thể tải danh sách hợp đồng.");
      }
    } finally {
      setLoading(false);
    }
  }, [selectedBuildingId, selectedStatus, debouncedSearch, page, loadExpiringContracts]);

  const handleRunExpiryReminders = async () => {
    setRunningReminders(true);
    try {
      const res = await contractsApi.runExpiryReminders();
      if (res.success && res.data) {
        toast.success(res.message || "Đã hoàn tất quét nhắc hợp đồng sắp hết hạn.");
        setExpiringContracts(res.data.expiringContracts);
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể chạy quét nhắc hết hạn.");
      } else {
        toast.error("Không thể chạy quét nhắc hết hạn.");
      }
    } finally {
      setRunningReminders(false);
    }
  };

  React.useEffect(() => {
    void loadContracts();
  }, [loadContracts]);

  const openCreateDialog = async () => {
    const today = getTodayIsoLocal();
    setRoomId("");
    setRepresentativeTenantId("");
    setStartDate(today);
    setEndDate(addMonthsToIsoDate(today, 12));
    setMonthlyRent("");
    setDepositAmount("");
    setVehicleCount("0");
    setActivateImmediately(true);
    setMemberRows([]);
    setTenantSearch("");
    setCreateOpen(true);

    setLoadingOptions(true);
    try {
      const [emptyRoomsRes, depositedRoomsRes, tenantsRes] = await Promise.all([
        roomsApi.list({ status: "EMPTY", page: 1, pageSize: 100 }),
        roomsApi.list({ status: "DEPOSITED", page: 1, pageSize: 100 }),
        tenantsApi.list({ page: 1, pageSize: 100 }),
      ]);

      const combinedRooms = [
        ...(emptyRoomsRes.data?.items ?? []),
        ...(depositedRoomsRes.data?.items ?? []),
      ].sort((a, b) => a.roomNumber.localeCompare(b.roomNumber));

      setAvailableRooms(combinedRooms);
      setTenantOptions(tenantsRes.data?.items ?? []);
    } catch {
      toast.error("Không thể nạp danh sách phòng khả dụng và khách thuê.");
    } finally {
      setLoadingOptions(false);
    }
  };

  const selectedRoom = React.useMemo(
    () => availableRooms.find((r) => r.id === roomId) ?? null,
    [availableRooms, roomId]
  );

  const handleRoomChange = (newRoomId: string) => {
    setRoomId(newRoomId);
    const found = availableRooms.find((r) => r.id === newRoomId);
    if (found) {
      setMonthlyRent(formatVNDInput(found.basePrice));
      setDepositAmount(formatVNDInput(found.basePrice));
      // Tự cắt bớt thành viên thừa nếu chuyển sang phòng có sức chứa nhỏ hơn
      const maxExtra = Math.max(0, found.maxOccupants - 1);
      setMemberRows((prev) => prev.slice(0, maxExtra));
    }
  };

  const handleAddMemberRow = () => {
    const maxOccupants = selectedRoom?.maxOccupants ?? 4;
    if (1 + memberRows.length >= maxOccupants) {
      toast.error(`Phòng này chỉ cho phép tối đa ${maxOccupants} người ở (đã gồm đại diện).`);
      return;
    }

    setMemberRows((prev) => [
      ...prev,
      {
        localKey: `${Date.now()}-${Math.random().toString(36).slice(2, 7)}`,
        fullName: "",
        identityNumber: "",
        phoneNumber: "",
        relationship: "",
      },
    ]);
  };

  const handleUpdateMemberRow = (
    localKey: string,
    field: keyof Omit<MemberDraftRow, "localKey">,
    value: string
  ) => {
    setMemberRows((prev) =>
      prev.map((row) => (row.localKey === localKey ? { ...row, [field]: value } : row))
    );
  };

  const handleRemoveMemberRow = (localKey: string) => {
    setMemberRows((prev) => prev.filter((row) => row.localKey !== localKey));
  };

  const handleSubmitCreate = async (event: React.FormEvent) => {
    event.preventDefault();

    if (!roomId) {
      toast.error("Vui lòng chọn phòng cho hợp đồng.");
      return;
    }
    if (!representativeTenantId) {
      toast.error("Vui lòng chọn khách thuê đại diện đứng tên hợp đồng.");
      return;
    }
    if (!startDate || !endDate || endDate <= startDate) {
      toast.error("Ngày kết thúc hợp đồng phải sau ngày bắt đầu.");
      return;
    }

    const parsedRent = parseVNDInput(monthlyRent);
    const parsedDeposit = parseVNDInput(depositAmount);
    const parsedVehicles = Number(vehicleCount);

    if (!Number.isFinite(parsedRent) || parsedRent <= 0) {
      toast.error("Giá thuê hàng tháng phải lớn hơn 0₫.");
      return;
    }
    if (!Number.isFinite(parsedDeposit) || parsedDeposit < 0) {
      toast.error("Tiền đặt cọc không hợp lệ.");
      return;
    }
    if (!Number.isFinite(parsedVehicles) || parsedVehicles < 0) {
      toast.error("Số lượng xe máy không hợp lệ.");
      return;
    }

    if (selectedRoom && 1 + memberRows.length > selectedRoom.maxOccupants) {
      toast.error(
        `Tổng số người (${1 + memberRows.length}) vượt quá sức chứa tối đa của ${selectedRoom.roomTypeLabel} (${selectedRoom.maxOccupants} người).`
      );
      return;
    }

    const membersPayload: CreateContractMemberInput[] = [];
    for (const row of memberRows) {
      if (!row.fullName.trim()) {
        toast.error("Vui lòng nhập họ tên cho tất cả thành viên ở cùng.");
        return;
      }
      membersPayload.push({
        tenantId: null,
        fullName: row.fullName.trim(),
        identityNumber: row.identityNumber.trim() || null,
        phoneNumber: row.phoneNumber.trim() || null,
        relationship: row.relationship.trim() || null,
        joinedAt: startDate,
      });
    }

    setSubmitting(true);
    try {
      const res = await contractsApi.create({
        roomId,
        representativeTenantId,
        startDate,
        endDate,
        monthlyRent: parsedRent,
        depositAmount: parsedDeposit,
        vehicleCount: parsedVehicles,
        activateImmediately,
        members: membersPayload,
      });

      if (res.success) {
        toast.success(res.message || "Lập hợp đồng thuê phòng thành công.");
        setCreateOpen(false);
        await loadContracts();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể lập hợp đồng thuê phòng.");
      } else {
        toast.error("Không thể lập hợp đồng thuê phòng.");
      }
    } finally {
      setSubmitting(false);
    }
  };

  const loadDetailInlinePdf = React.useCallback(async (contractId: string) => {
    setDetailInlinePdfLoading(true);
    setDetailInlinePdfUrl(null);
    try {
      const pdfRes = await contractsApi.getPdfUrl(contractId);
      if (pdfRes.success && pdfRes.data?.signedPdfUrl) {
        setDetailInlinePdfUrl(resolveMediaUrl(pdfRes.data.signedPdfUrl));
      }
    } catch {
      setDetailInlinePdfUrl(null);
    } finally {
      setDetailInlinePdfLoading(false);
    }
  }, []);

  const handleOpenDetail = async (contractId: string) => {
    setDetailOpen(true);
    setDetailLoading(true);
    setSelectedDetail(null);
    setDetailInlinePdfUrl(null);
    try {
      const res = await contractsApi.getById(contractId);
      if (res.success && res.data) {
        setSelectedDetail(res.data);
        if (res.data.hasSignedPdf) {
          void loadDetailInlinePdf(res.data.id);
        }
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể tải chi tiết hợp đồng.");
      } else {
        toast.error("Không thể tải chi tiết hợp đồng.");
      }
      setDetailOpen(false);
    } finally {
      setDetailLoading(false);
    }
  };

  const handleActivateDraft = async (contractId: string) => {
    setActivatingId(contractId);
    try {
      const res = await contractsApi.activate(contractId);
      if (res.success && res.data) {
        toast.success(res.message || "Đã kích hoạt hợp đồng thành công.");
        if (selectedDetail?.id === contractId) {
          setSelectedDetail(res.data);
        }
        await loadContracts();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể kích hoạt hợp đồng.");
      } else {
        toast.error("Không thể kích hoạt hợp đồng.");
      }
    } finally {
      setActivatingId(null);
    }
  };

  const openRenewDialog = (contract: ContractDetail) => {
    const nextStart = addDaysToIsoDate(contract.endDate, 1);
    setRenewTarget(contract);
    setRenewStartDate(nextStart);
    setRenewEndDate(addMonthsToIsoDate(nextStart, 12));
    setRenewMonthlyRent(formatVNDInput(contract.monthlyRent));
    setRenewDepositAmount(formatVNDInput(contract.depositAmount));
    setRenewVehicleCount(String(contract.vehicleCount));
    setRenewCopyMembers(true);
    setRenewOpen(true);
  };

  const handleSubmitRenew = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!renewTarget) return;

    if (!renewStartDate || renewStartDate <= renewTarget.endDate) {
      toast.error("Ngày bắt đầu kỳ mới phải sau ngày kết thúc hợp đồng hiện tại.");
      return;
    }
    if (!renewEndDate || renewEndDate <= renewStartDate) {
      toast.error("Ngày kết thúc kỳ mới phải sau ngày bắt đầu.");
      return;
    }

    const parsedRent = parseVNDInput(renewMonthlyRent);
    const parsedDeposit = parseVNDInput(renewDepositAmount);
    const parsedVehicles = Number(renewVehicleCount);

    if (!Number.isFinite(parsedRent) || parsedRent <= 0) {
      toast.error("Giá thuê hàng tháng phải lớn hơn 0₫.");
      return;
    }
    if (!Number.isFinite(parsedDeposit) || parsedDeposit < 0) {
      toast.error("Tiền đặt cọc không hợp lệ.");
      return;
    }
    if (!Number.isFinite(parsedVehicles) || parsedVehicles < 0 || parsedVehicles > 20) {
      toast.error("Số lượng xe máy không hợp lệ.");
      return;
    }

    setRenewSubmitting(true);
    try {
      const res = await contractsApi.renew(renewTarget.id, {
        newStartDate: renewStartDate,
        newEndDate: renewEndDate,
        newMonthlyRent: parsedRent,
        newDepositAmount: parsedDeposit,
        vehicleCount: parsedVehicles,
        copyMembers: renewCopyMembers,
      });

      if (res.success && res.data) {
        toast.success(res.message || "Gia hạn hợp đồng thành công.");
        setRenewOpen(false);
        setSelectedDetail(res.data);
        setDetailInlinePdfUrl(null);
        await loadContracts();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể gia hạn hợp đồng.");
      } else {
        toast.error("Không thể gia hạn hợp đồng.");
      }
    } finally {
      setRenewSubmitting(false);
    }
  };

  const openTerminateDialog = (contract: ContractDetail) => {
    const today = getTodayIsoLocal();
    setTerminateTarget(contract);
    setTerminateNoticeDate(today);
    setTerminateActualEndDate(addDaysToIsoDate(today, 30));
    setTerminateNextRoomStatus("EMPTY");
    setTerminateReason("");
    setTerminateOpen(true);
  };

  const terminationPreview = React.useMemo(() => {
    if (!terminateTarget) return null;
    const noticeDays = diffDaysIso(terminateNoticeDate, terminateActualEndDate);
    if (noticeDays === null || noticeDays < 0) {
      return {
        valid: false as const,
        noticeDays,
      };
    }
    const penaltyApplied = noticeDays < 30;
    const forfeitedAmount = penaltyApplied
      ? Math.round(terminateTarget.depositAmount * 0.5)
      : 0;
    const refundedAmount = terminateTarget.depositAmount - forfeitedAmount;
    return {
      valid: true as const,
      noticeDays,
      penaltyApplied,
      depositAmount: terminateTarget.depositAmount,
      forfeitedAmount,
      refundedAmount,
    };
  }, [terminateTarget, terminateNoticeDate, terminateActualEndDate]);

  const handleSubmitTerminate = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!terminateTarget) return;

    if (!terminationPreview || !terminationPreview.valid) {
      toast.error("Ngày trả phòng phải lớn hơn hoặc bằng ngày báo trước.");
      return;
    }

    const reason = terminateReason.trim();
    if (reason.length < 3) {
      toast.error("Vui lòng nhập lý do chấm dứt hợp đồng tối thiểu 3 ký tự.");
      return;
    }

    setTerminateSubmitting(true);
    try {
      const res = await contractsApi.terminate(terminateTarget.id, {
        noticeDate: terminateNoticeDate,
        actualEndDate: terminateActualEndDate,
        terminationReason: reason,
        nextRoomStatus: terminateNextRoomStatus,
      });

      if (res.success) {
        toast.success(res.message || "Đã chấm dứt hợp đồng thành công.");
        setTerminateOpen(false);
        await Promise.all([handleOpenDetail(terminateTarget.id), loadContracts()]);
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể chấm dứt hợp đồng.");
      } else {
        toast.error("Không thể chấm dứt hợp đồng.");
      }
    } finally {
      setTerminateSubmitting(false);
    }
  };

  const triggerPdfFilePicker = (contractId: string) => {
    pdfUploadTargetIdRef.current = contractId;
    pdfInputRef.current?.click();
  };

  const handlePdfInputChange = async (event: React.ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    event.target.value = "";
    const targetContractId = pdfUploadTargetIdRef.current;
    if (!file || !targetContractId) return;

    const isPdfExt = file.name.toLowerCase().endsWith(".pdf");
    const isPdfMime = !file.type || file.type === "application/pdf";
    if (!isPdfExt || !isPdfMime) {
      toast.error("Chỉ chấp nhận tệp hợp đồng định dạng PDF (.pdf).");
      return;
    }

    if (file.size > 10 * 1024 * 1024) {
      toast.error("Tệp PDF hợp đồng vượt quá giới hạn tối đa 10MB.");
      return;
    }

    setUploadingPdfId(targetContractId);
    try {
      const res = await contractsApi.uploadPdf(targetContractId, file);
      if (res.success) {
        toast.success(res.message || "Đã tải lên bản PDF hợp đồng thành công.");
        if (selectedDetail?.id === targetContractId) {
          setSelectedDetail((prev) => (prev ? { ...prev, hasSignedPdf: true } : prev));
          void loadDetailInlinePdf(targetContractId);
        }
        await loadContracts();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Tải lên PDF hợp đồng thất bại.");
      } else {
        toast.error("Tải lên PDF hợp đồng thất bại.");
      }
    } finally {
      setUploadingPdfId(null);
    }
  };

  const handleViewContractPdf = async (contractId: string, contractCode: string) => {
    setOpeningPdfId(contractId);
    try {
      const res = await contractsApi.getPdfUrl(contractId);
      if (res.success && res.data?.signedPdfUrl) {
        setPreviewFiles([
          {
            id: contractId,
            url: resolveMediaUrl(res.data.signedPdfUrl),
            title: `Hợp đồng ${contractCode}`,
            type: "pdf",
          },
        ]);
        setPreviewOpen(true);
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể mở bản PDF hợp đồng.");
      } else {
        toast.error("Không thể mở bản PDF hợp đồng.");
      }
    } finally {
      setOpeningPdfId(null);
    }
  };

  const filteredTenantOptions = React.useMemo(() => {
    const kw = normalizeVietnameseSearch(tenantSearch);
    if (!kw) return tenantOptions;
    return tenantOptions.filter((t) => {
      const nameNorm = normalizeVietnameseSearch(t.fullName);
      const idNorm = normalizeVietnameseSearch(t.identityNumber);
      const phoneNorm = normalizeVietnameseSearch(t.phoneNumber);
      const emailNorm = normalizeVietnameseSearch(t.email);
      return (
        nameNorm.includes(kw) ||
        idNorm.includes(kw) ||
        phoneNorm.includes(kw) ||
        emailNorm.includes(kw)
      );
    });
  }, [tenantOptions, tenantSearch]);

  const selectedTenantOption = React.useMemo(
    () => tenantOptions.find((t) => t.id === representativeTenantId) ?? null,
    [tenantOptions, representativeTenantId]
  );

  const items = pagedData?.items ?? [];
  const totalCount = pagedData?.totalCount ?? 0;
  const activeCount = items.filter((c) => c.status === "ACTIVE").length;
  const draftCount = items.filter((c) => c.status === "DRAFT").length;

  const totalOccupantsPreview = 1 + memberRows.length;
  const maxOccupantsAllowed = selectedRoom?.maxOccupants ?? 4;

  return (
    <AppShell title="Quản lý Hợp đồng">
      <div className="space-y-5">
        {/* Header */}
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
          <h1 className="text-2xl font-bold tracking-tight text-foreground">
            Hợp đồng Thuê phòng
          </h1>
          <div className="flex flex-wrap items-center gap-2">
            {user?.role === "OWNER" && (
              <Button
                type="button"
                variant="outline"
                disabled={runningReminders}
                onClick={() => void handleRunExpiryReminders()}
                className="min-h-[44px] gap-1.5 text-xs"
              >
                {runningReminders ? (
                  <Loader2 className="h-4 w-4 animate-spin" />
                ) : (
                  <BellRing className="h-4 w-4" />
                )}
                Quét nhắc hết hạn
              </Button>
            )}
            <Button
              type="button"
              variant="outline"
              size="icon"
              aria-label="Làm mới danh sách hợp đồng"
              onClick={() => void loadContracts()}
              disabled={loading}
              className="h-11 w-11"
            >
              <RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} />
            </Button>
            <Button
              type="button"
              onClick={() => void openCreateDialog()}
              className="min-h-[44px] gap-1.5"
            >
              <Plus className="h-4 w-4" />
              Lập hợp đồng mới
            </Button>
          </div>
        </div>

        {/* Nhắc nhở trực tiếp hợp đồng sắp hết hạn */}
        <ExpiringContractsBanner
          items={expiringContracts}
          mode="staff"
          onSelectContract={(contractId) => void handleOpenDetail(contractId)}
        />

        {/* KPI Strip */}
        <div className="grid grid-cols-2 lg:grid-cols-4 gap-3">
          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-primary/10 text-primary shrink-0">
              <FileText className="h-5 w-5" />
            </div>
            <div>
              <div className="text-xs text-muted-foreground">Tổng hợp đồng</div>
              <div className="text-xl font-bold tabular-nums">{totalCount}</div>
            </div>
          </div>

          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-emerald-500/10 text-emerald-600 shrink-0">
              <FileCheck2 className="h-5 w-5" />
            </div>
            <div>
              <div className="text-xs text-muted-foreground">Đang hiệu lực</div>
              <div className="text-xl font-bold tabular-nums">{activeCount}</div>
            </div>
          </div>

          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-amber-500/10 text-amber-600 shrink-0">
              <Clock className="h-5 w-5" />
            </div>
            <div>
              <div className="text-xs text-muted-foreground">Bản nháp chờ ký</div>
              <div className="text-xl font-bold tabular-nums">{draftCount}</div>
            </div>
          </div>

          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-sky-500/10 text-sky-600 shrink-0">
              <Calendar className="h-5 w-5" />
            </div>
            <div>
              <div className="text-xs text-muted-foreground">Sắp hết hạn</div>
              <div className="text-xl font-bold tabular-nums">{expiringContracts.length}</div>
            </div>
          </div>
        </div>

        {/* Bộ lọc & tìm kiếm */}
        <div className="rounded-xl border border-border bg-card p-3 space-y-3">
          <div className="flex flex-col md:flex-row md:items-center gap-3">
            <div className="relative flex-1">
              <Search className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
              <Input
                value={searchInput}
                onChange={(e) => setSearchInput(e.target.value)}
                placeholder="Tìm mã hợp đồng, số phòng, tên hoặc SĐT khách đại diện..."
                className="pl-9 h-10 text-sm"
              />
            </div>

            <select
              aria-label="Lọc theo dãy trọ"
              value={selectedBuildingId}
              onChange={(e) => {
                setSelectedBuildingId(e.target.value);
                setPage(1);
              }}
              className="h-10 rounded-lg border border-input bg-background px-3 text-xs font-medium text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
            >
              <option value="">Tất cả dãy trọ</option>
              {buildings.map((b) => (
                <option key={b.id} value={b.id}>
                  {b.name}
                </option>
              ))}
            </select>
          </div>

          <div className="flex flex-wrap items-center gap-1.5">
            {(
              [
                { value: "", label: "Tất cả" },
                { value: "ACTIVE", label: "Đang hiệu lực" },
                { value: "DRAFT", label: "Bản nháp" },
                { value: "EXPIRED", label: "Hết hạn" },
                { value: "TERMINATED", label: "Đã chấm dứt" },
              ] as const
            ).map((pill) => {
              const active = selectedStatus === pill.value;
              return (
                <button
                  key={pill.label}
                  type="button"
                  onClick={() => {
                    setSelectedStatus(pill.value as ContractStatusCode | "");
                    setPage(1);
                  }}
                  className={`rounded-full px-3 py-1.5 text-xs font-medium border transition-colors min-h-[34px] ${
                    active
                      ? "bg-primary text-primary-foreground border-primary"
                      : "bg-background text-foreground border-border hover:bg-muted"
                  }`}
                >
                  {pill.label}
                </button>
              );
            })}
          </div>
        </div>

        {/* Danh sách Hợp đồng */}
        {loading ? (
          <div className="rounded-xl border border-border bg-card py-16 flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
            <Loader2 className="h-6 w-6 animate-spin text-primary" />
            Đang tải danh sách hợp đồng...
          </div>
        ) : items.length === 0 ? (
          <div className="rounded-xl border border-dashed border-border bg-card py-14 text-center space-y-3 px-4">
            <FileText className="h-9 w-9 mx-auto text-muted-foreground/70" />
            <div>
              <p className="text-sm font-semibold text-foreground">Chưa có hợp đồng thuê phòng nào</p>
              <p className="text-xs text-muted-foreground mt-1">
                Nhấn &ldquo;Lập hợp đồng mới&rdquo; để tạo hợp đồng cho phòng đang trống hoặc đã đặt cọc.
              </p>
            </div>
            <Button
              type="button"
              onClick={() => void openCreateDialog()}
              size="sm"
              className="gap-1.5 min-h-[40px]"
            >
              <Plus className="h-4 w-4" />
              Lập hợp đồng đầu tiên
            </Button>
          </div>
        ) : (
          <>
            {/* Desktop Table */}
            <div className="hidden md:block rounded-xl border border-border bg-card overflow-hidden">
              <div className="overflow-x-auto">
                <table className="w-full text-sm">
                  <thead>
                    <tr className="border-b border-border bg-muted/40 text-left text-xs font-semibold text-muted-foreground">
                      <th className="px-4 py-3">Mã hợp đồng</th>
                      <th className="px-4 py-3">Phòng &amp; Dãy</th>
                      <th className="px-4 py-3">Đại diện &amp; Sĩ số</th>
                      <th className="px-4 py-3">Hiệu lực</th>
                      <th className="px-4 py-3">Giá thuê / Cọc</th>
                      <th className="px-4 py-3">Trạng thái</th>
                      <th className="px-4 py-3 text-right">Thao tác</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border">
                    {items.map((contract) => (
                      <tr key={contract.id} className="hover:bg-muted/25 transition-colors">
                        <td className="px-4 py-3.5">
                          <div className="font-mono text-xs font-bold text-foreground">
                            {contract.contractCode}
                          </div>
                          <div className="text-[11px] text-muted-foreground mt-0.5 tabular-nums">
                            {contract.vehicleCount} xe máy
                          </div>
                        </td>

                        <td className="px-4 py-3.5">
                          <div className="font-semibold text-foreground">Phòng {contract.roomNumber}</div>
                          <div className="text-xs text-muted-foreground">{contract.buildingName}</div>
                        </td>

                        <td className="px-4 py-3.5">
                          <div className="font-medium text-foreground">{contract.representativeName}</div>
                          <div className="text-xs text-muted-foreground tabular-nums flex items-center gap-2 mt-0.5">
                            <span>{contract.representativePhone}</span>
                            <span>·</span>
                            <span className="inline-flex items-center gap-1 font-medium text-foreground">
                              <Users className="h-3 w-3" />
                              {contract.currentOccupants}/{contract.maxOccupants}
                            </span>
                          </div>
                        </td>

                        <td className="px-4 py-3.5 text-xs tabular-nums text-muted-foreground">
                          <div>{formatDateVN(contract.startDate)}</div>
                          <div>&rarr; {formatDateVN(contract.endDate)}</div>
                        </td>

                        <td className="px-4 py-3.5 tabular-nums">
                          <div className="font-semibold text-foreground">
                            {formatVND(contract.monthlyRent)}
                          </div>
                          <div className="text-[11px] text-muted-foreground">
                            Cọc: {formatVND(contract.depositAmount)}
                          </div>
                        </td>

                        <td className="px-4 py-3.5">
                          <div className="flex flex-col items-start gap-1">
                            <Badge variant={getStatusBadgeVariant(contract.status)}>
                              {contract.statusLabel}
                            </Badge>
                            <span
                              className={`text-[11px] font-medium ${
                                contract.hasSignedPdf ? "text-emerald-600" : "text-muted-foreground"
                              }`}
                            >
                              {contract.hasSignedPdf ? "Đã có PDF" : "Chưa có PDF"}
                            </span>
                          </div>
                        </td>

                        <td className="px-4 py-3.5">
                          <div className="flex items-center justify-end gap-1.5">
                            {contract.status === "DRAFT" && (
                              <Button
                                type="button"
                                size="sm"
                                disabled={activatingId === contract.id}
                                onClick={() => void handleActivateDraft(contract.id)}
                                className="h-8 gap-1 text-xs"
                              >
                                {activatingId === contract.id ? (
                                  <Loader2 className="h-3.5 w-3.5 animate-spin" />
                                ) : (
                                  <PlayCircle className="h-3.5 w-3.5" />
                                )}
                                Kích hoạt
                              </Button>
                            )}

                            {contract.hasSignedPdf && (
                              <Button
                                type="button"
                                variant="outline"
                                size="sm"
                                disabled={openingPdfId === contract.id}
                                onClick={() =>
                                  void handleViewContractPdf(contract.id, contract.contractCode)
                                }
                                className="h-8 gap-1 text-xs"
                                title="Xem trực tiếp bản PDF hợp đồng"
                              >
                                {openingPdfId === contract.id ? (
                                  <Loader2 className="h-3.5 w-3.5 animate-spin" />
                                ) : (
                                  <FileText className="h-3.5 w-3.5" />
                                )}
                                Xem PDF
                              </Button>
                            )}

                            <Button
                              type="button"
                              variant="outline"
                              size="sm"
                              disabled={uploadingPdfId === contract.id}
                              onClick={() => triggerPdfFilePicker(contract.id)}
                              className="h-8 gap-1 text-xs"
                              title="Tải lên bản scan PDF hợp đồng đã ký (tối đa 10MB)"
                            >
                              {uploadingPdfId === contract.id ? (
                                <Loader2 className="h-3.5 w-3.5 animate-spin" />
                              ) : (
                                <Upload className="h-3.5 w-3.5" />
                              )}
                              PDF
                            </Button>

                            <Button
                              type="button"
                              variant="outline"
                              size="sm"
                              onClick={() => void handleOpenDetail(contract.id)}
                              className="h-8 gap-1 text-xs"
                            >
                              <Eye className="h-3.5 w-3.5" />
                              Chi tiết
                            </Button>
                          </div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>

            {/* Mobile Card List (360px+) */}
            <div className="md:hidden space-y-3">
              {items.map((contract) => (
                <div
                  key={contract.id}
                  className="rounded-xl border border-border bg-card p-4 space-y-3"
                >
                  <div className="flex items-start justify-between gap-2">
                    <div className="min-w-0">
                      <div className="font-mono text-xs font-bold text-primary">
                        {contract.contractCode}
                      </div>
                      <h3 className="font-bold text-base text-foreground mt-0.5">
                        Phòng {contract.roomNumber} · {contract.buildingName}
                      </h3>
                    </div>
                    <Badge variant={getStatusBadgeVariant(contract.status)}>
                      {contract.statusLabel}
                    </Badge>
                  </div>

                  <div className="space-y-1 text-xs text-muted-foreground">
                    <div>
                      Đại diện: <strong className="text-foreground">{contract.representativeName}</strong> ({contract.representativePhone})
                    </div>
                    <div className="flex items-center gap-3 tabular-nums">
                      <span className="inline-flex items-center gap-1">
                        <Users className="h-3.5 w-3.5" />
                        {contract.currentOccupants}/{contract.maxOccupants} người
                      </span>
                      <span className="inline-flex items-center gap-1">
                        <Bike className="h-3.5 w-3.5" />
                        {contract.vehicleCount} xe
                      </span>
                    </div>
                    <div className="tabular-nums">
                      Hiệu lực: {formatDateVN(contract.startDate)} &rarr; {formatDateVN(contract.endDate)}
                    </div>
                  </div>

                  <div className="flex items-baseline justify-between pt-2 border-t border-border tabular-nums">
                    <span className="text-xs text-muted-foreground">
                      Cọc: {formatVND(contract.depositAmount)}
                    </span>
                    <span className="text-base font-bold text-foreground">
                      {formatVND(contract.monthlyRent)}
                      <span className="text-[11px] font-normal text-muted-foreground">/tháng</span>
                    </span>
                  </div>

                  <div className="grid grid-cols-2 gap-2 pt-1">
                    <Button
                      type="button"
                      variant="outline"
                      onClick={() => void handleOpenDetail(contract.id)}
                      className="min-h-[44px] gap-1.5 text-xs"
                    >
                      <Eye className="h-3.5 w-3.5" />
                      Xem chi tiết
                    </Button>

                    {contract.hasSignedPdf ? (
                      <Button
                        type="button"
                        variant="outline"
                        disabled={openingPdfId === contract.id}
                        onClick={() =>
                          void handleViewContractPdf(contract.id, contract.contractCode)
                        }
                        className="min-h-[44px] gap-1.5 text-xs"
                      >
                        {openingPdfId === contract.id ? (
                          <Loader2 className="h-3.5 w-3.5 animate-spin" />
                        ) : (
                          <FileText className="h-3.5 w-3.5" />
                        )}
                        Xem PDF
                      </Button>
                    ) : (
                      <Button
                        type="button"
                        variant="outline"
                        disabled={uploadingPdfId === contract.id}
                        onClick={() => triggerPdfFilePicker(contract.id)}
                        className="min-h-[44px] gap-1.5 text-xs"
                      >
                        {uploadingPdfId === contract.id ? (
                          <Loader2 className="h-3.5 w-3.5 animate-spin" />
                        ) : (
                          <Upload className="h-3.5 w-3.5" />
                        )}
                        Tải PDF
                      </Button>
                    )}

                    {contract.status === "DRAFT" && (
                      <Button
                        type="button"
                        disabled={activatingId === contract.id}
                        onClick={() => void handleActivateDraft(contract.id)}
                        className="min-h-[44px] gap-1.5 text-xs col-span-2"
                      >
                        {activatingId === contract.id ? (
                          <Loader2 className="h-3.5 w-3.5 animate-spin" />
                        ) : (
                          <PlayCircle className="h-3.5 w-3.5" />
                        )}
                        Kích hoạt hợp đồng
                      </Button>
                    )}
                  </div>
                </div>
              ))}
            </div>

            {/* Phân trang */}
            {pagedData && pagedData.totalPages > 1 && (
              <div className="flex items-center justify-between gap-2 pt-1">
                <span className="text-xs text-muted-foreground tabular-nums">
                  Trang {pagedData.pageNumber} / {pagedData.totalPages} ({pagedData.totalCount} hợp đồng)
                </span>
                <div className="flex items-center gap-2">
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    disabled={!pagedData.hasPreviousPage}
                    onClick={() => setPage((p) => Math.max(1, p - 1))}
                    className="min-h-[38px] gap-1 text-xs"
                  >
                    <ChevronLeft className="h-4 w-4" />
                    Trước
                  </Button>
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    disabled={!pagedData.hasNextPage}
                    onClick={() => setPage((p) => p + 1)}
                    className="min-h-[38px] gap-1 text-xs"
                  >
                    Sau
                    <ChevronRight className="h-4 w-4" />
                  </Button>
                </div>
              </div>
            )}
          </>
        )}
      </div>

      {/* Dialog Lập Hợp đồng Thuê phòng mới */}
      <Dialog open={createOpen} onOpenChange={setCreateOpen}>
        <DialogContent className="sm:max-w-2xl max-h-[92vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle>Lập hợp đồng mới</DialogTitle>
            <DialogDescription className="sr-only">Biểu mẫu lập hợp đồng thuê phòng</DialogDescription>
          </DialogHeader>

          {loadingOptions ? (
            <div className="py-12 flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
              <Loader2 className="h-6 w-6 animate-spin text-primary" />
              Đang tải danh sách phòng trống và hồ sơ khách thuê...
            </div>
          ) : (
            <form onSubmit={handleSubmitCreate} className="space-y-5">
              {/* Chọn phòng */}
              <div className="space-y-2">
                <label htmlFor="contract-room" className="text-sm font-semibold text-foreground">
                  Phòng trọ *
                </label>
                {availableRooms.length === 0 ? (
                  <div className="rounded-xl border border-dashed border-border p-3 text-xs text-muted-foreground">
                    Hiện không có phòng trống hoặc đặt cọc nào sẵn sàng lập hợp đồng.
                  </div>
                ) : (
                  <select
                    id="contract-room"
                    required
                    value={roomId}
                    onChange={(e) => handleRoomChange(e.target.value)}
                    className="w-full h-11 rounded-lg border border-input bg-background px-3 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
                  >
                    <option value="">-- Chọn phòng trọ --</option>
                    {availableRooms.map((r) => (
                      <option key={r.id} value={r.id}>
                        {r.roomNumber} · {r.buildingName} ({r.roomTypeLabel} - tối đa {r.maxOccupants} người · {formatVND(r.basePrice)} · {r.statusLabel})
                      </option>
                    ))}
                  </select>
                )}

                {selectedRoom && (
                  <div className="rounded-xl bg-primary/5 border border-primary/20 px-3.5 py-2.5 flex flex-wrap items-center justify-between gap-2 text-xs">
                    <span>
                      <strong>{selectedRoom.roomTypeLabel}</strong> · {selectedRoom.areaSquareMeters} m² · Tối đa{" "}
                      <strong>{selectedRoom.maxOccupants} người</strong>
                    </span>
                    <span className="font-semibold text-primary tabular-nums">
                      Giá niêm yết: {formatVND(selectedRoom.basePrice)}/tháng
                    </span>
                  </div>
                )}
              </div>

              {/* Chọn khách thuê đại diện */}
              <div className="space-y-2">
                <div className="flex items-center justify-between gap-2">
                  <label htmlFor="contract-rep" className="text-sm font-semibold text-foreground">
                    Khách thuê đại diện đứng tên *
                  </label>
                  <Link
                    href="/tenants"
                    className="text-xs font-medium text-primary hover:underline"
                  >
                    + Tạo hồ sơ khách mới
                  </Link>
                </div>

                <div className="relative">
                  <Search className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
                  <Input
                    id="contract-rep"
                    value={tenantSearch}
                    onChange={(e) => setTenantSearch(e.target.value)}
                    placeholder="Tìm khách thuê theo tên không dấu, CCCD, SĐT hoặc email..."
                    className="pl-9 pr-16 h-10 text-sm"
                  />
                  {tenantSearch && (
                    <button
                      type="button"
                      onClick={() => setTenantSearch("")}
                      className="absolute right-2.5 top-1/2 -translate-y-1/2 text-xs font-medium text-muted-foreground hover:text-foreground px-1.5 py-0.5 rounded"
                    >
                      Xóa lọc
                    </button>
                  )}
                </div>

                {selectedTenantOption && (
                  <div className="rounded-lg border border-primary/35 bg-primary/5 px-3 py-2 flex items-center justify-between gap-2 text-xs">
                    <div className="min-w-0">
                      <span className="font-semibold text-primary">{selectedTenantOption.fullName}</span>
                      <span className="text-muted-foreground ml-2 tabular-nums">
                        CCCD: {selectedTenantOption.identityNumber} · {selectedTenantOption.phoneNumber}
                      </span>
                    </div>
                    <button
                      type="button"
                      onClick={() => setRepresentativeTenantId("")}
                      className="text-xs font-medium text-muted-foreground hover:text-rose-600 shrink-0"
                    >
                      Bỏ chọn
                    </button>
                  </div>
                )}

                <div className="rounded-lg border border-input bg-background overflow-hidden">
                  <div className="px-3 py-1.5 bg-muted/40 border-b border-border flex items-center justify-between text-[11px] text-muted-foreground tabular-nums">
                    <span>Chọn khách thuê đại diện</span>
                    <span>
                      {filteredTenantOptions.length} / {tenantOptions.length} hồ sơ
                    </span>
                  </div>

                  {filteredTenantOptions.length === 0 ? (
                    <div className="py-5 px-3 text-center text-xs text-muted-foreground">
                      Không tìm thấy khách thuê khớp từ khóa &ldquo;{tenantSearch.trim()}&rdquo;.
                    </div>
                  ) : (
                    <div className="max-h-44 overflow-y-auto divide-y divide-border">
                      {filteredTenantOptions.map((t) => {
                        const isSelected = t.id === representativeTenantId;
                        return (
                          <button
                            key={t.id}
                            type="button"
                            onClick={() => setRepresentativeTenantId(t.id)}
                            className={`w-full text-left px-3 py-2.5 flex items-center justify-between gap-2 text-xs transition-colors ${
                              isSelected
                                ? "bg-primary/10 text-foreground"
                                : "hover:bg-muted/60 text-foreground"
                            }`}
                          >
                            <div className="min-w-0">
                              <div className="font-semibold truncate">{t.fullName}</div>
                              <div className="text-[11px] text-muted-foreground tabular-nums truncate">
                                CCCD: {t.identityNumber} · SĐT: {t.phoneNumber}
                              </div>
                            </div>
                            {isSelected && (
                              <CheckCircle2 className="h-4 w-4 text-primary shrink-0" />
                            )}
                          </button>
                        );
                      })}
                    </div>
                  )}
                </div>
              </div>

              {/* Thời hạn & Tài chính */}
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3.5">
                <div className="space-y-1.5">
                  <label htmlFor="contract-start" className="text-sm font-medium text-foreground">
                    Ngày bắt đầu *
                  </label>
                  <Input
                    id="contract-start"
                    type="date"
                    required
                    value={startDate}
                    onChange={(e) => setStartDate(e.target.value)}
                  />
                </div>

                <div className="space-y-1.5">
                  <div className="flex items-center justify-between">
                    <label htmlFor="contract-end" className="text-sm font-medium text-foreground">
                      Ngày kết thúc *
                    </label>
                    <div className="flex items-center gap-1">
                      <button
                        type="button"
                        onClick={() => startDate && setEndDate(addMonthsToIsoDate(startDate, 6))}
                        className="rounded px-1.5 py-0.5 text-[11px] font-medium bg-muted hover:bg-primary/15 text-foreground"
                      >
                        6 tháng
                      </button>
                      <button
                        type="button"
                        onClick={() => startDate && setEndDate(addMonthsToIsoDate(startDate, 12))}
                        className="rounded px-1.5 py-0.5 text-[11px] font-medium bg-muted hover:bg-primary/15 text-foreground"
                      >
                        12 tháng
                      </button>
                    </div>
                  </div>
                  <Input
                    id="contract-end"
                    type="date"
                    required
                    value={endDate}
                    onChange={(e) => setEndDate(e.target.value)}
                  />
                </div>

                <div className="space-y-1.5">
                  <label htmlFor="contract-rent" className="text-sm font-medium text-foreground">
                    Giá thuê tháng *
                  </label>
                  <Input
                    id="contract-rent"
                    type="text"
                    inputMode="numeric"
                    required
                    value={monthlyRent}
                    onChange={(e) => setMonthlyRent(formatVNDInput(e.target.value))}
                    placeholder="2.500.000"
                    className="tabular-nums"
                  />
                </div>

                <div className="space-y-1.5">
                  <label htmlFor="contract-deposit" className="text-sm font-medium text-foreground">
                    Tiền đặt cọc *
                  </label>
                  <Input
                    id="contract-deposit"
                    type="text"
                    inputMode="numeric"
                    required
                    value={depositAmount}
                    onChange={(e) => setDepositAmount(formatVNDInput(e.target.value))}
                    placeholder="2.500.000"
                    className="tabular-nums"
                  />
                </div>

                <div className="space-y-1.5">
                  <label htmlFor="contract-vehicles" className="text-sm font-medium text-foreground">
                    Số xe máy
                  </label>
                  <Input
                    id="contract-vehicles"
                    type="number"
                    min={0}
                    max={20}
                    value={vehicleCount}
                    onChange={(e) => setVehicleCount(e.target.value)}
                    className="tabular-nums"
                  />
                </div>

                <div className="flex items-end pb-1">
                  <label className="inline-flex items-center gap-2.5 text-xs font-medium text-foreground cursor-pointer select-none">
                    <input
                      type="checkbox"
                      checked={activateImmediately}
                      onChange={(e) => setActivateImmediately(e.target.checked)}
                      className="h-4 w-4 rounded border-input accent-primary"
                    />
                    <span>Kích hoạt ngay &amp; chuyển phòng sang Đang thuê</span>
                  </label>
                </div>
              </div>

              {/* Danh sách thành viên ở cùng */}
              <div className="space-y-2.5 pt-2 border-t border-border">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div className="flex items-center gap-2">
                    <span className="text-sm font-semibold text-foreground">Người ở cùng</span>
                    <span className="text-xs text-muted-foreground tabular-nums">
                      {totalOccupantsPreview}/{maxOccupantsAllowed} người
                    </span>
                  </div>
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    disabled={!selectedRoom || totalOccupantsPreview >= maxOccupantsAllowed}
                    onClick={handleAddMemberRow}
                    className="min-h-[36px] gap-1 text-xs"
                  >
                    <UserPlus className="h-3.5 w-3.5" />
                    Thêm người ở cùng
                  </Button>
                </div>

                {memberRows.length > 0 && (
                  <div className="space-y-2.5">
                    {memberRows.map((row, idx) => (
                      <div
                        key={row.localKey}
                        className="rounded-xl border border-border bg-muted/25 p-3 space-y-2.5"
                      >
                        <div className="flex items-center justify-between text-xs">
                          <span className="font-semibold text-foreground">
                            Thành viên #{idx + 1}
                          </span>
                          <button
                            type="button"
                            onClick={() => handleRemoveMemberRow(row.localKey)}
                            className="inline-flex items-center gap-1 text-rose-600 hover:underline"
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                            Xóa
                          </button>
                        </div>

                        <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
                          <Input
                            required
                            value={row.fullName}
                            onChange={(e) =>
                              handleUpdateMemberRow(row.localKey, "fullName", e.target.value)
                            }
                            placeholder="Họ và tên *"
                            className="h-9 text-xs"
                          />
                          <Input
                            inputMode="numeric"
                            maxLength={12}
                            value={row.identityNumber}
                            onChange={(e) =>
                              handleUpdateMemberRow(
                                row.localKey,
                                "identityNumber",
                                e.target.value.replace(/\D/g, "").slice(0, 12)
                              )
                            }
                            placeholder="Số CCCD"
                            className="h-9 text-xs font-mono tabular-nums"
                          />
                          <Input
                            inputMode="tel"
                            value={row.phoneNumber}
                            onChange={(e) =>
                              handleUpdateMemberRow(row.localKey, "phoneNumber", e.target.value)
                            }
                            placeholder="Số điện thoại"
                            className="h-9 text-xs tabular-nums"
                          />
                          <Input
                            value={row.relationship}
                            onChange={(e) =>
                              handleUpdateMemberRow(row.localKey, "relationship", e.target.value)
                            }
                            placeholder="Quan hệ"
                            className="h-9 text-xs"
                          />
                        </div>
                      </div>
                    ))}
                  </div>
                )}
              </div>

              <DialogFooter className="gap-2 pt-2">
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => setCreateOpen(false)}
                  className="min-h-[42px]"
                >
                  Hủy
                </Button>
                <Button
                  type="submit"
                  disabled={submitting || availableRooms.length === 0}
                  className="min-h-[42px] gap-1.5"
                >
                  {submitting && <Loader2 className="h-4 w-4 animate-spin" />}
                  {activateImmediately ? "Lập & Kích hoạt hợp đồng" : "Lưu bản nháp hợp đồng"}
                </Button>
              </DialogFooter>
            </form>
          )}
        </DialogContent>
      </Dialog>

      {/* Dialog Chi tiết Hợp đồng (tự hiển thị PDF trực tiếp nếu đã tải lên) */}
      <Dialog open={detailOpen} onOpenChange={setDetailOpen}>
        <DialogContent className="sm:max-w-3xl max-h-[92vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle>
              {selectedDetail
                ? `Hợp đồng ${selectedDetail.contractCode}`
                : "Chi tiết hợp đồng"}
            </DialogTitle>
            <DialogDescription className="sr-only">Chi tiết hợp đồng thuê phòng</DialogDescription>
          </DialogHeader>

          {detailLoading ? (
            <div className="py-12 flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
              <Loader2 className="h-5 w-5 animate-spin text-primary" />
              Đang tải thông tin hợp đồng...
            </div>
          ) : selectedDetail ? (
            <div className="space-y-4 text-sm">
              <div className="flex flex-wrap items-center justify-between gap-2 pb-3 border-b border-border">
                <div>
                  <div className="font-bold text-base">
                    Phòng {selectedDetail.room.roomNumber} · {selectedDetail.room.buildingName}
                  </div>
                  <div className="text-xs text-muted-foreground">
                    {selectedDetail.room.roomTypeLabel} · Sĩ số {selectedDetail.currentOccupants}/{selectedDetail.maxOccupants} người
                  </div>
                </div>
                <Badge variant={getStatusBadgeVariant(selectedDetail.status)}>
                  {selectedDetail.statusLabel}
                </Badge>
              </div>

              {/* Tài chính */}
              <div className="grid grid-cols-2 sm:grid-cols-3 gap-2.5 text-xs">
                <div className="rounded-xl border border-border bg-muted/30 p-3">
                  <div className="text-muted-foreground">Giá thuê tháng</div>
                  <div className="font-bold text-sm text-foreground mt-0.5 tabular-nums">
                    {formatVND(selectedDetail.monthlyRent)}
                  </div>
                </div>
                <div className="rounded-xl border border-border bg-muted/30 p-3">
                  <div className="text-muted-foreground">Tiền đặt cọc</div>
                  <div className="font-bold text-sm text-foreground mt-0.5 tabular-nums">
                    {formatVND(selectedDetail.depositAmount)}
                  </div>
                </div>
                <div className="rounded-xl border border-border bg-muted/30 p-3 col-span-2 sm:col-span-1">
                  <div className="text-muted-foreground">Số xe máy</div>
                  <div className="font-bold text-sm text-foreground mt-0.5 tabular-nums">
                    {selectedDetail.vehicleCount} xe
                  </div>
                </div>
              </div>

              {/* Chuỗi lịch sử gia hạn nối tiếp */}
              {(selectedDetail.previousContractId || selectedDetail.renewedContractId) && (
                <div className="rounded-xl border border-primary/25 bg-primary/5 p-3 text-xs flex flex-wrap items-center justify-between gap-2">
                  <div className="inline-flex items-center gap-1.5 font-semibold text-primary">
                    <History className="h-3.5 w-3.5" />
                    Chuỗi lịch sử hợp đồng
                  </div>
                  <div className="flex flex-wrap items-center gap-1.5">
                    {selectedDetail.previousContractId && (
                      <Button
                        type="button"
                        variant="outline"
                        size="sm"
                        onClick={() => void handleOpenDetail(selectedDetail.previousContractId!)}
                        className="h-7 gap-1 text-xs font-mono"
                      >
                        Kỳ trước: {selectedDetail.previousContractCode || "Xem"}
                      </Button>
                    )}
                    {selectedDetail.renewedContractId && (
                      <Button
                        type="button"
                        variant="outline"
                        size="sm"
                        onClick={() => void handleOpenDetail(selectedDetail.renewedContractId!)}
                        className="h-7 gap-1 text-xs font-mono"
                      >
                        Kỳ kế tiếp: {selectedDetail.renewedContractCode || "Xem"}
                        <ArrowRight className="h-3 w-3" />
                      </Button>
                    )}
                  </div>
                </div>
              )}

              {/* Thông tin quyết toán khi đã chấm dứt */}
              {selectedDetail.status === "TERMINATED" && (
                <div className="rounded-xl border border-rose-200 bg-rose-50/70 p-3.5 text-xs space-y-2">
                  <div className="font-semibold text-rose-700">
                    Quyết toán chấm dứt hợp đồng
                  </div>
                  <div className="grid grid-cols-1 sm:grid-cols-3 gap-2 tabular-nums">
                    <div>
                      <span className="text-muted-foreground block">Ngày trả phòng</span>
                      <strong className="text-foreground">{formatDateVN(selectedDetail.actualEndDate)}</strong>
                    </div>
                    <div>
                      <span className="text-muted-foreground block">Tiền cọc hoàn trả</span>
                      <strong className="text-emerald-700">
                        {formatVND(selectedDetail.refundedDepositAmount ?? 0)}
                      </strong>
                    </div>
                    <div>
                      <span className="text-muted-foreground block">Tiền cọc khấu trừ</span>
                      <strong className="text-rose-700">
                        {formatVND(
                          Math.max(
                            0,
                            selectedDetail.depositAmount - (selectedDetail.refundedDepositAmount ?? 0)
                          )
                        )}
                      </strong>
                    </div>
                  </div>
                  {selectedDetail.terminationReason && (
                    <div className="pt-1 border-t border-rose-200/70 text-muted-foreground">
                      Lý do: <span className="text-foreground">{selectedDetail.terminationReason}</span>
                    </div>
                  )}
                </div>
              )}

              {/* Thời hạn */}
              <div className="rounded-xl border border-border p-3 text-xs space-y-1 tabular-nums">
                <div className="font-semibold text-foreground">Thời hạn hợp đồng</div>
                <div className="text-muted-foreground">
                  Từ <strong>{formatDateVN(selectedDetail.startDate)}</strong> đến{" "}
                  <strong>{formatDateVN(selectedDetail.endDate)}</strong>
                </div>
              </div>

              {/* Đại diện */}
              <div className="rounded-xl border border-border p-3 text-xs space-y-1">
                <div className="font-semibold text-foreground">Khách thuê đại diện</div>
                <div>
                  <strong>{selectedDetail.representativeTenant.fullName}</strong> · CCCD:{" "}
                  <span className="font-mono tabular-nums">
                    {selectedDetail.representativeTenant.identityNumber}
                  </span>
                </div>
                <div className="text-muted-foreground tabular-nums">
                  SĐT: {selectedDetail.representativeTenant.phoneNumber}
                  {selectedDetail.representativeTenant.email
                    ? ` · ${selectedDetail.representativeTenant.email}`
                    : ""}
                </div>
              </div>

              {/* Thành viên ở cùng */}
              <div className="space-y-2">
                <div className="text-xs font-semibold uppercase tracking-wider text-muted-foreground">
                  Thành viên ở cùng ({selectedDetail.members.length})
                </div>
                {selectedDetail.members.length === 0 ? (
                  <p className="text-xs text-muted-foreground">
                    Không có thành viên ở cùng.
                  </p>
                ) : (
                  <div className="rounded-xl border border-border divide-y divide-border text-xs">
                    {selectedDetail.members.map((m) => (
                      <div key={m.id} className="px-3.5 py-2.5 flex items-center justify-between gap-2">
                        <div>
                          <div className="font-semibold text-foreground">{m.fullName}</div>
                          <div className="text-muted-foreground tabular-nums">
                            {m.relationship ? `${m.relationship} · ` : ""}
                            {m.identityNumber ? `CCCD: ${m.identityNumber}` : "Chưa cập nhật CCCD"}
                            {m.phoneNumber ? ` · ${m.phoneNumber}` : ""}
                          </div>
                        </div>
                        <span className="text-[11px] text-muted-foreground tabular-nums shrink-0">
                          Vào: {formatDateVN(m.joinedAt)}
                        </span>
                      </div>
                    ))}
                  </div>
                )}
              </div>

              {/* Bản PDF hợp đồng — hiển thị trực tiếp */}
              <div className="rounded-xl border border-border overflow-hidden bg-background">
                <div className="px-3.5 py-2.5 border-b border-border bg-muted/30 flex flex-wrap items-center justify-between gap-2 text-xs">
                  <div className="font-semibold text-foreground">
                    {selectedDetail.hasSignedPdf
                      ? `Hợp đồng ${selectedDetail.contractCode}.pdf`
                      : "Chưa có tệp PDF"}
                  </div>
                  <div className="flex flex-wrap items-center gap-1.5 shrink-0">
                    {selectedDetail.hasSignedPdf && detailInlinePdfUrl && (
                      <>
                        <Button
                          type="button"
                          variant="outline"
                          size="sm"
                          onClick={() => {
                            setPreviewFiles([
                              {
                                id: selectedDetail.id,
                                url: detailInlinePdfUrl,
                                title: `Hợp đồng ${selectedDetail.contractCode}`,
                                type: "pdf",
                              },
                            ]);
                            setPreviewOpen(true);
                          }}
                          className="h-8 gap-1 text-xs"
                        >
                          <Maximize2 className="h-3.5 w-3.5" />
                          Toàn màn hình
                        </Button>
                        <a
                          href={detailInlinePdfUrl}
                          download={`${selectedDetail.contractCode}.pdf`}
                          target="_blank"
                          rel="noopener noreferrer"
                          className="inline-flex h-8 items-center gap-1 rounded-md border border-input bg-background px-2.5 text-xs font-medium hover:bg-accent"
                        >
                          <Download className="h-3.5 w-3.5" />
                          Tải xuống
                        </a>
                        <a
                          href={detailInlinePdfUrl}
                          target="_blank"
                          rel="noopener noreferrer"
                          className="inline-flex h-8 items-center gap-1 rounded-md border border-input bg-background px-2.5 text-xs font-medium hover:bg-accent"
                        >
                          <ExternalLink className="h-3.5 w-3.5" />
                          Tab mới
                        </a>
                      </>
                    )}
                    <Button
                      type="button"
                      variant="outline"
                      size="sm"
                      disabled={uploadingPdfId === selectedDetail.id}
                      onClick={() => triggerPdfFilePicker(selectedDetail.id)}
                      className="h-8 gap-1 text-xs"
                    >
                      {uploadingPdfId === selectedDetail.id ? (
                        <Loader2 className="h-3.5 w-3.5 animate-spin" />
                      ) : (
                        <Upload className="h-3.5 w-3.5" />
                      )}
                      {selectedDetail.hasSignedPdf ? "Thay PDF" : "Tải lên PDF"}
                    </Button>
                  </div>
                </div>

                {selectedDetail.hasSignedPdf && (
                  detailInlinePdfLoading ? (
                    <div className="h-[400px] flex flex-col items-center justify-center gap-2 text-xs text-muted-foreground">
                      <Loader2 className="h-5 w-5 animate-spin text-primary" />
                      Đang tải bản PDF hợp đồng...
                    </div>
                  ) : detailInlinePdfUrl ? (
                    <PdfInlineViewer
                      url={detailInlinePdfUrl}
                      title={`Hợp đồng PDF ${selectedDetail.contractCode}`}
                      fileName={`${selectedDetail.contractCode}.pdf`}
                      className="w-full h-[460px] border-0 bg-white"
                    />
                  ) : (
                    <div className="py-8 text-center text-xs text-muted-foreground space-y-2">
                      <p>Không thể tải bản xem trước PDF lúc này.</p>
                      <Button
                        type="button"
                        variant="outline"
                        size="sm"
                        onClick={() => void loadDetailInlinePdf(selectedDetail.id)}
                      >
                        Thử tải lại
                      </Button>
                    </div>
                  )
                )}
              </div>

              <DialogFooter className="flex-wrap gap-2 pt-2">
                {selectedDetail.status === "DRAFT" && (
                  <Button
                    type="button"
                    disabled={activatingId === selectedDetail.id}
                    onClick={() => void handleActivateDraft(selectedDetail.id)}
                    className="min-h-[42px] gap-1.5"
                  >
                    {activatingId === selectedDetail.id ? (
                      <Loader2 className="h-4 w-4 animate-spin" />
                    ) : (
                      <CheckCircle2 className="h-4 w-4" />
                    )}
                    Kích hoạt hợp đồng ngay
                  </Button>
                )}
                {(selectedDetail.status === "ACTIVE" || selectedDetail.status === "EXPIRED") &&
                  !selectedDetail.renewedContractId && (
                    <Button
                      type="button"
                      onClick={() => openRenewDialog(selectedDetail)}
                      className="min-h-[42px] gap-1.5"
                    >
                      <RotateCcw className="h-4 w-4" />
                      Gia hạn
                    </Button>
                  )}
                {selectedDetail.status === "ACTIVE" && (
                  <Button
                    type="button"
                    variant="outline"
                    onClick={() => openTerminateDialog(selectedDetail)}
                    className="min-h-[42px] gap-1.5 text-rose-600 border-rose-300 hover:bg-rose-50 hover:text-rose-700"
                  >
                    <Ban className="h-4 w-4" />
                    Chấm dứt
                  </Button>
                )}
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => setDetailOpen(false)}
                  className="min-h-[42px]"
                >
                  Đóng
                </Button>
              </DialogFooter>
            </div>
          ) : null}
        </DialogContent>
      </Dialog>

      {/* Dialog Gia hạn Hợp đồng nối tiếp */}
      <Dialog open={renewOpen} onOpenChange={setRenewOpen}>
        <DialogContent className="sm:max-w-lg max-h-[92vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle>Gia hạn hợp đồng</DialogTitle>
            <DialogDescription className="sr-only">
              Biểu mẫu gia hạn hợp đồng thuê phòng
            </DialogDescription>
          </DialogHeader>

          {renewTarget && (
            <form onSubmit={handleSubmitRenew} className="space-y-4">
              <div className="rounded-xl border border-border bg-muted/30 px-3.5 py-2.5 text-xs space-y-1">
                <div className="font-semibold text-foreground">
                  {renewTarget.contractCode} · Phòng {renewTarget.room.roomNumber} · {renewTarget.room.buildingName}
                </div>
                <div className="text-muted-foreground tabular-nums">
                  Khách đại diện: {renewTarget.representativeTenant.fullName} · Hết hạn hiện tại:{" "}
                  <strong className="text-foreground">{formatDateVN(renewTarget.endDate)}</strong>
                </div>
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3.5">
                <div className="space-y-1.5">
                  <div className="flex items-center min-h-[24px]">
                    <label htmlFor="renew-start" className="text-sm font-medium text-foreground whitespace-nowrap">
                      Ngày bắt đầu kỳ mới *
                    </label>
                  </div>
                  <Input
                    id="renew-start"
                    type="date"
                    required
                    value={renewStartDate}
                    onChange={(e) => setRenewStartDate(e.target.value)}
                  />
                </div>

                <div className="space-y-1.5">
                  <div className="flex items-center justify-between gap-2 min-h-[24px]">
                    <label htmlFor="renew-end" className="text-sm font-medium text-foreground whitespace-nowrap">
                      Ngày kết thúc *
                    </label>
                    <div className="flex items-center gap-1 shrink-0">
                      <button
                        type="button"
                        onClick={() =>
                          renewStartDate && setRenewEndDate(addMonthsToIsoDate(renewStartDate, 6))
                        }
                        className="rounded px-2 py-0.5 text-[11px] font-medium bg-muted hover:bg-primary/15 text-foreground whitespace-nowrap shrink-0"
                      >
                        +6 tháng
                      </button>
                      <button
                        type="button"
                        onClick={() =>
                          renewStartDate && setRenewEndDate(addMonthsToIsoDate(renewStartDate, 12))
                        }
                        className="rounded px-2 py-0.5 text-[11px] font-medium bg-muted hover:bg-primary/15 text-foreground whitespace-nowrap shrink-0"
                      >
                        +12 tháng
                      </button>
                    </div>
                  </div>
                  <Input
                    id="renew-end"
                    type="date"
                    required
                    value={renewEndDate}
                    onChange={(e) => setRenewEndDate(e.target.value)}
                  />
                </div>

                <div className="space-y-1.5">
                  <label htmlFor="renew-rent" className="text-sm font-medium text-foreground">
                    Giá thuê tháng *
                  </label>
                  <Input
                    id="renew-rent"
                    type="text"
                    inputMode="numeric"
                    required
                    value={renewMonthlyRent}
                    onChange={(e) => setRenewMonthlyRent(formatVNDInput(e.target.value))}
                    placeholder="2.500.000"
                    className="tabular-nums"
                  />
                </div>

                <div className="space-y-1.5">
                  <label htmlFor="renew-deposit" className="text-sm font-medium text-foreground">
                    Tiền đặt cọc *
                  </label>
                  <Input
                    id="renew-deposit"
                    type="text"
                    inputMode="numeric"
                    required
                    value={renewDepositAmount}
                    onChange={(e) => setRenewDepositAmount(formatVNDInput(e.target.value))}
                    placeholder="2.500.000"
                    className="tabular-nums"
                  />
                </div>

                <div className="space-y-1.5">
                  <label htmlFor="renew-vehicles" className="text-sm font-medium text-foreground">
                    Số xe máy
                  </label>
                  <Input
                    id="renew-vehicles"
                    type="number"
                    min={0}
                    max={20}
                    value={renewVehicleCount}
                    onChange={(e) => setRenewVehicleCount(e.target.value)}
                    className="tabular-nums"
                  />
                </div>

                <div className="flex items-end pb-1">
                  <label className="inline-flex items-center gap-2.5 text-xs font-medium text-foreground cursor-pointer select-none">
                    <input
                      type="checkbox"
                      checked={renewCopyMembers}
                      onChange={(e) => setRenewCopyMembers(e.target.checked)}
                      className="h-4 w-4 rounded border-input accent-primary"
                    />
                    <span>Giữ danh sách người ở cùng</span>
                  </label>
                </div>
              </div>

              <DialogFooter className="gap-2 pt-2">
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => setRenewOpen(false)}
                  className="min-h-[42px]"
                >
                  Hủy
                </Button>
                <Button
                  type="submit"
                  disabled={renewSubmitting}
                  className="min-h-[42px] gap-1.5"
                >
                  {renewSubmitting && <Loader2 className="h-4 w-4 animate-spin" />}
                  Xác nhận gia hạn
                </Button>
              </DialogFooter>
            </form>
          )}
        </DialogContent>
      </Dialog>

      {/* Dialog Chấm dứt Hợp đồng & Quyết toán Cọc */}
      <Dialog open={terminateOpen} onOpenChange={setTerminateOpen}>
        <DialogContent className="sm:max-w-lg max-h-[92vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle>Chấm dứt hợp đồng</DialogTitle>
            <DialogDescription className="sr-only">
              Biểu mẫu chấm dứt hợp đồng và quyết toán tiền đặt cọc
            </DialogDescription>
          </DialogHeader>

          {terminateTarget && (
            <form onSubmit={handleSubmitTerminate} className="space-y-4">
              <div className="rounded-xl border border-border bg-muted/30 px-3.5 py-2.5 text-xs space-y-1">
                <div className="font-semibold text-foreground">
                  {terminateTarget.contractCode} · Phòng {terminateTarget.room.roomNumber} · {terminateTarget.room.buildingName}
                </div>
                <div className="text-muted-foreground tabular-nums">
                  Khách đại diện: {terminateTarget.representativeTenant.fullName} · Tiền đặt cọc:{" "}
                  <strong className="text-foreground">{formatVND(terminateTarget.depositAmount)}</strong>
                </div>
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3.5">
                <div className="space-y-1.5">
                  <label htmlFor="terminate-notice" className="text-sm font-medium text-foreground">
                    Ngày báo trước *
                  </label>
                  <Input
                    id="terminate-notice"
                    type="date"
                    required
                    value={terminateNoticeDate}
                    onChange={(e) => setTerminateNoticeDate(e.target.value)}
                  />
                </div>

                <div className="space-y-1.5">
                  <label htmlFor="terminate-actual-end" className="text-sm font-medium text-foreground">
                    Ngày trả phòng *
                  </label>
                  <Input
                    id="terminate-actual-end"
                    type="date"
                    required
                    value={terminateActualEndDate}
                    onChange={(e) => setTerminateActualEndDate(e.target.value)}
                  />
                </div>
              </div>

              <div className="space-y-1.5">
                <label htmlFor="terminate-room-status" className="text-sm font-medium text-foreground">
                  Trạng thái phòng sau trả *
                </label>
                <select
                  id="terminate-room-status"
                  value={terminateNextRoomStatus}
                  onChange={(e) =>
                    setTerminateNextRoomStatus(e.target.value as "EMPTY" | "MAINTENANCE")
                  }
                  className="w-full h-11 rounded-lg border border-input bg-background px-3 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
                >
                  <option value="EMPTY">Trống</option>
                  <option value="MAINTENANCE">Đang sửa</option>
                </select>
              </div>

              <div className="space-y-1.5">
                <label htmlFor="terminate-reason" className="text-sm font-medium text-foreground">
                  Lý do chấm dứt *
                </label>
                <textarea
                  id="terminate-reason"
                  rows={3}
                  required
                  value={terminateReason}
                  onChange={(e) => setTerminateReason(e.target.value)}
                  placeholder="Nhập lý do khách trả phòng..."
                  className="w-full rounded-lg border border-input bg-background px-3 py-2 text-sm text-foreground placeholder:text-muted-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary resize-none"
                />
              </div>

              {/* Bảng quyết toán cọc theo thời gian thực */}
              {terminationPreview && (
                terminationPreview.valid ? (
                  <div
                    className={`rounded-xl border p-3.5 text-xs space-y-2.5 ${
                      terminationPreview.penaltyApplied
                        ? "border-amber-300 bg-amber-50/80"
                        : "border-emerald-300 bg-emerald-50/80"
                    }`}
                  >
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <span className="font-semibold text-foreground inline-flex items-center gap-1.5">
                        {terminationPreview.penaltyApplied ? (
                          <AlertTriangle className="h-4 w-4 text-amber-600" />
                        ) : (
                          <CheckCircle2 className="h-4 w-4 text-emerald-600" />
                        )}
                        Quyết toán tiền đặt cọc
                      </span>
                      <Badge variant={terminationPreview.penaltyApplied ? "warning" : "success"}>
                        {terminationPreview.penaltyApplied
                          ? "Khấu trừ 50% cọc"
                          : "Hoàn 100% cọc"}
                      </Badge>
                    </div>

                    <div className="grid grid-cols-2 gap-y-1.5 text-xs tabular-nums">
                      <span className="text-muted-foreground">Số ngày báo trước</span>
                      <span className="text-right font-semibold text-foreground">
                        {terminationPreview.noticeDays} ngày
                      </span>

                      <span className="text-muted-foreground">Tiền đặt cọc</span>
                      <span className="text-right font-medium text-foreground">
                        {formatVND(terminationPreview.depositAmount)}
                      </span>

                      <span className="text-muted-foreground">Tiền khấu trừ</span>
                      <span className="text-right font-semibold text-rose-600">
                        {terminationPreview.forfeitedAmount > 0
                          ? `-${formatVND(terminationPreview.forfeitedAmount)}`
                          : formatVND(0)}
                      </span>

                      <span className="font-semibold text-foreground pt-1.5 border-t border-border">
                        Tiền hoàn trả khách
                      </span>
                      <span className="text-right font-bold text-sm text-primary pt-1.5 border-t border-border">
                        {formatVND(terminationPreview.refundedAmount)}
                      </span>
                    </div>
                  </div>
                ) : (
                  <div className="rounded-xl border border-rose-300 bg-rose-50/80 p-3 text-xs text-rose-700">
                    Ngày trả phòng phải lớn hơn hoặc bằng ngày báo trước.
                  </div>
                )
              )}

              <DialogFooter className="gap-2 pt-2">
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => setTerminateOpen(false)}
                  className="min-h-[42px]"
                >
                  Hủy
                </Button>
                <Button
                  type="submit"
                  variant="destructive"
                  disabled={terminateSubmitting || !terminationPreview?.valid}
                  className="min-h-[42px] gap-1.5"
                >
                  {terminateSubmitting && <Loader2 className="h-4 w-4 animate-spin" />}
                  Xác nhận chấm dứt
                </Button>
              </DialogFooter>
            </form>
          )}
        </DialogContent>
      </Dialog>

      {/* Input ẩn phục vụ chọn file PDF hợp đồng (tối đa 10MB) */}
      <input
        ref={pdfInputRef}
        type="file"
        accept="application/pdf,.pdf"
        onChange={(e) => void handlePdfInputChange(e)}
        className="hidden"
      />

      {/* Trình xem trực tiếp PDF Hợp đồng bằng Signed URL 15 phút */}
      <FilePreviewModal
        open={previewOpen}
        onOpenChange={setPreviewOpen}
        files={previewFiles}
        initialIndex={0}
      />
    </AppShell>
  );
}

export default function ContractsPage() {
  return (
    <RoleGuard allowedRoles={["OWNER", "MANAGER"]}>
      <React.Suspense
        fallback={
          <div className="min-h-screen flex items-center justify-center bg-background">
            <Loader2 className="h-6 w-6 animate-spin text-primary" />
          </div>
        }
      >
        <ContractsContent />
      </React.Suspense>
    </RoleGuard>
  );
}
