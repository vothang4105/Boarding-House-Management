"use client";

import * as React from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { Loader2 } from "lucide-react";
import { RoleGuard } from "@/components/auth/RoleGuard";

function ManageRoomsRedirect() {
  const router = useRouter();
  const searchParams = useSearchParams();

  React.useEffect(() => {
    const params = new URLSearchParams();
    params.set("view", "list");
    const buildingId = searchParams.get("buildingId");
    if (buildingId) {
      params.set("buildingId", buildingId);
    }
    router.replace(`/room-grid?${params.toString()}`);
  }, [router, searchParams]);

  return (
    <div className="min-h-screen flex flex-col items-center justify-center gap-2 bg-background text-sm text-muted-foreground">
      <Loader2 className="h-6 w-6 animate-spin text-primary" />
      <span>Đang chuyển đến màn hình Phòng trọ...</span>
    </div>
  );
}

export default function ManageRoomsPage() {
  return (
    <RoleGuard allowedRoles={["OWNER", "MANAGER"]}>
      <React.Suspense
        fallback={
          <div className="min-h-screen flex items-center justify-center bg-background">
            <Loader2 className="h-6 w-6 animate-spin text-primary" />
          </div>
        }
      >
        <ManageRoomsRedirect />
      </React.Suspense>
    </RoleGuard>
  );
}
