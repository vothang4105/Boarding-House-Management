"use client";

import * as React from "react";
import Link from "next/link";
import { toast } from "sonner";
import { AppShell } from "@/components/layout/AppShell";
import { Card, CardHeader, CardTitle, CardContent } from "@/components/ui/card";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { formatVND } from "@/lib/formatters";
import { BedDouble, ArrowLeft, PhoneCall } from "lucide-react";

type PublicRoomTypeFilter = "ALL" | "SINGLE" | "DOUBLE" | "FAMILY";
type PublicPriceFilter = "ALL" | "UNDER_2500" | "FROM_2500";

interface PublicRoomShowcase {
  id: string;
  roomNumber: string;
  buildingName: string;
  roomType: "SINGLE" | "DOUBLE" | "FAMILY";
  roomTypeLabel: string;
  price: number;
  area: number;
  amenities: string[];
}

const samplePublicRooms: PublicRoomShowcase[] = [
  {
    id: "a108",
    roomNumber: "Phòng A108",
    buildingName: "Dãy A — Khu Nhà Trọ Lan Anh",
    roomType: "SINGLE",
    roomTypeLabel: "Phòng đơn · 1 người",
    price: 1900000,
    area: 18,
    amenities: ["Gác lửng", "WC riêng", "Wi-Fi tốc độ cao", "Bãi xe có mái che"],
  },
  {
    id: "b201",
    roomNumber: "Phòng B201",
    buildingName: "Dãy B — Khu Nhà Trọ Lan Anh",
    roomType: "DOUBLE",
    roomTypeLabel: "Phòng đôi · 2 người",
    price: 2600000,
    area: 24,
    amenities: ["Máy lạnh", "Ban công thoáng", "Máy nước nóng", "WC riêng"],
  },
  {
    id: "c204",
    roomNumber: "Phòng C204",
    buildingName: "Dãy C — Khu Nhà Trọ Lan Anh",
    roomType: "FAMILY",
    roomTypeLabel: "Phòng gia đình · 4 người",
    price: 3800000,
    area: 34,
    amenities: ["Máy lạnh", "Kệ bếp riêng", "Cửa sổ lớn", "An ninh camera 24/7"],
  },
];

export default function PublicRoomsPage() {
  const [typeFilter, setTypeFilter] = React.useState<PublicRoomTypeFilter>("ALL");
  const [priceFilter, setPriceFilter] = React.useState<PublicPriceFilter>("ALL");

  const filteredRooms = React.useMemo(() => {
    return samplePublicRooms.filter((room) => {
      if (typeFilter !== "ALL" && room.roomType !== typeFilter) return false;
      if (priceFilter === "UNDER_2500" && room.price >= 2500000) return false;
      if (priceFilter === "FROM_2500" && room.price < 2500000) return false;
      return true;
    });
  }, [typeFilter, priceFilter]);

  return (
    <AppShell title="Danh sách phòng trống">
      <div className="space-y-5">
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
          <h1 className="text-2xl font-bold tracking-tight text-foreground">
            Phòng đang trống
          </h1>
          <Link href="/">
            <Button variant="outline" size="sm" className="min-h-[40px] gap-2">
              <ArrowLeft className="w-4 h-4" /> Trang chủ
            </Button>
          </Link>
        </div>

        {/* Bộ lọc nhanh loại phòng & mức giá */}
        <div className="flex flex-wrap items-center gap-2">
          <select
            aria-label="Lọc theo loại phòng"
            value={typeFilter}
            onChange={(e) => setTypeFilter(e.target.value as PublicRoomTypeFilter)}
            className="h-10 rounded-lg border border-input bg-card px-3 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
          >
            <option value="ALL">Tất cả loại phòng</option>
            <option value="SINGLE">Phòng đơn</option>
            <option value="DOUBLE">Phòng đôi</option>
            <option value="FAMILY">Phòng gia đình</option>
          </select>

          <select
            aria-label="Lọc theo mức giá"
            value={priceFilter}
            onChange={(e) => setPriceFilter(e.target.value as PublicPriceFilter)}
            className="h-10 rounded-lg border border-input bg-card px-3 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
          >
            <option value="ALL">Tất cả mức giá</option>
            <option value="UNDER_2500">Dưới 2.500.000₫</option>
            <option value="FROM_2500">Từ 2.500.000₫ trở lên</option>
          </select>
        </div>

        {filteredRooms.length === 0 ? (
          <Card className="py-12 text-center text-sm text-muted-foreground">
            Không có phòng trống phù hợp với bộ lọc hiện tại.
          </Card>
        ) : (
          <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
            {filteredRooms.map((room) => (
              <Card key={room.id} className="flex flex-col justify-between hover:shadow-md transition-shadow">
                <CardHeader className="pb-3">
                  <div className="flex items-center justify-between gap-2">
                    <div className="flex items-center gap-2 min-w-0">
                      <BedDouble className="w-5 h-5 text-primary shrink-0" />
                      <CardTitle className="text-lg truncate">{room.roomNumber}</CardTitle>
                    </div>
                    <Badge variant="success" className="whitespace-nowrap shrink-0">
                      Sẵn sàng thuê
                    </Badge>
                  </div>
                  <p className="text-xs text-muted-foreground">
                    {room.buildingName} · {room.roomTypeLabel}
                  </p>
                </CardHeader>
                <CardContent className="space-y-3">
                  <div className="flex items-baseline justify-between border-b pb-2">
                    <span className="text-sm text-muted-foreground">Giá thuê tháng</span>
                    <span className="text-lg font-bold text-primary tabular-nums whitespace-nowrap">
                      {formatVND(room.price)}
                    </span>
                  </div>
                  <div className="text-xs text-muted-foreground tabular-nums">
                    Diện tích: <span className="font-medium text-foreground">{room.area} m²</span>
                  </div>
                  <div className="flex flex-wrap gap-1.5 pt-1">
                    {room.amenities.map((item) => (
                      <span
                        key={item}
                        className="inline-block px-2 py-0.5 text-[11px] bg-muted rounded-md text-muted-foreground"
                      >
                        {item}
                      </span>
                    ))}
                  </div>
                  <Button
                    type="button"
                    onClick={() =>
                      toast.success(`Vui lòng gọi Chủ trọ Chị Lan (0909 123 456) để hẹn xem ${room.roomNumber}.`)
                    }
                    className="w-full mt-3 gap-2 min-h-[44px]"
                  >
                    <PhoneCall className="w-4 h-4" /> Liên hệ đặt lịch xem phòng
                  </Button>
                </CardContent>
              </Card>
            ))}
          </div>
        )}
      </div>
    </AppShell>
  );
}
