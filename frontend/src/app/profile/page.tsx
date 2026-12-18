"use client";

import * as React from "react";
import { AppShell } from "@/components/layout/AppShell";
import { RoleGuard } from "@/components/auth/RoleGuard";
import { ProfileSettingsView } from "@/components/profile/ProfileSettingsView";

export default function ProfilePage() {
  return (
    <RoleGuard allowedRoles={["OWNER", "MANAGER", "TENANT"]}>
      <AppShell title="Hồ sơ cá nhân">
        <ProfileSettingsView />
      </AppShell>
    </RoleGuard>
  );
}
