"use client";

import * as React from "react";
import { useRouter } from "next/navigation";
import { toast } from "sonner";
import { Loader2 } from "lucide-react";
import { useAuth } from "@/providers/AuthProvider";
import type { UserRoleCode } from "@/types/domain";

interface RoleGuardProps {
  allowedRoles: UserRoleCode[];
  children: React.ReactNode;
}

export function RoleGuard({ allowedRoles, children }: RoleGuardProps) {
  const router = useRouter();
  const { user, isAuthenticated, isLoading, isLoggingOut } = useAuth();
  const redirectedRef = React.useRef(false);

  React.useEffect(() => {
    if (isLoading || isLoggingOut || redirectedRef.current) return;

    if (!isAuthenticated || !user) {
      redirectedRef.current = true;
      router.replace("/login");
      return;
    }

    if (!allowedRoles.includes(user.role)) {
      redirectedRef.current = true;
      toast.error("Bạn không có quyền truy cập khu vực này.");
      router.replace(user.role === "TENANT" ? "/portal" : "/dashboard");
    }
  }, [allowedRoles, isAuthenticated, isLoading, isLoggingOut, router, user]);

  if (isLoading) {
    return (
      <div className="min-h-screen flex flex-col items-center justify-center gap-3 bg-background px-4 text-center">
        <Loader2 className="h-7 w-7 animate-spin text-primary" />
        <p className="text-sm font-medium text-muted-foreground">
          Đang xác thực phiên làm việc...
        </p>
      </div>
    );
  }

  if (!isAuthenticated || !user || !allowedRoles.includes(user.role)) {
    return null;
  }

  return <>{children}</>;
}
