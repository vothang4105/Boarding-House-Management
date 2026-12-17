"use client";

import * as React from "react";
import axios from "axios";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { toast } from "sonner";
import {
  Eye,
  EyeOff,
  KeyRound,
  Loader2,
  Save,
  UserRound,
} from "lucide-react";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Button } from "@/components/ui/button";
import { Badge } from "@/components/ui/badge";
import { usersApi } from "@/lib/api-client";
import { useAuth } from "@/providers/AuthProvider";
import type { ApiResponse } from "@/types/api";

const profileSchema = z.object({
  fullName: z
    .string()
    .trim()
    .min(1, "Vui lòng nhập họ và tên.")
    .max(150, "Họ và tên không được vượt quá 150 ký tự."),
  phoneNumber: z
    .string()
    .trim()
    .regex(/^0\d{9,10}$/, "Số điện thoại phải bắt đầu bằng số 0 và có 10–11 chữ số."),
});

const changePasswordSchema = z
  .object({
    currentPassword: z.string().min(1, "Vui lòng nhập mật khẩu hiện tại."),
    newPassword: z
      .string()
      .min(8, "Mật khẩu mới phải có ít nhất 8 ký tự.")
      .max(128, "Mật khẩu không được vượt quá 128 ký tự."),
    confirmPassword: z.string().min(1, "Vui lòng xác nhận mật khẩu mới."),
  })
  .refine((data) => data.newPassword === data.confirmPassword, {
    message: "Mật khẩu xác nhận không khớp.",
    path: ["confirmPassword"],
  });

type ProfileFormValues = z.infer<typeof profileSchema>;
type ChangePasswordFormValues = z.infer<typeof changePasswordSchema>;

function getRoleBadgeText(role?: string): string {
  switch (role) {
    case "OWNER":
      return "Chủ trọ";
    case "MANAGER":
      return "Quản lý dãy";
    case "TENANT":
      return "Khách thuê";
    default:
      return "Thành viên";
  }
}

export function ProfileSettingsView() {
  const { user, updateLocalUser } = useAuth();
  const [showPasswords, setShowPasswords] = React.useState(false);

  const profileForm = useForm<ProfileFormValues>({
    resolver: zodResolver(profileSchema),
    defaultValues: {
      fullName: user?.fullName ?? "",
      phoneNumber: user?.phoneNumber ?? "",
    },
  });

  const passwordForm = useForm<ChangePasswordFormValues>({
    resolver: zodResolver(changePasswordSchema),
    defaultValues: {
      currentPassword: "",
      newPassword: "",
      confirmPassword: "",
    },
  });

  React.useEffect(() => {
    if (user) {
      profileForm.reset({
        fullName: user.fullName,
        phoneNumber: user.phoneNumber,
      });
    }
  }, [profileForm, user]);

  const onUpdateProfile = async (values: ProfileFormValues) => {
    try {
      const response = await usersApi.updateProfile({
        fullName: values.fullName.trim(),
        phoneNumber: values.phoneNumber.trim(),
      });

      if (response.success && response.data) {
        updateLocalUser({
          fullName: response.data.fullName,
          phoneNumber: response.data.phoneNumber,
        });
        toast.success("Cập nhật thông tin cá nhân thành công.");
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể cập nhật thông tin cá nhân.");
      } else {
        toast.error("Không thể cập nhật thông tin cá nhân.");
      }
    }
  };

  const onChangePassword = async (values: ChangePasswordFormValues) => {
    try {
      const response = await usersApi.changePassword({
        currentPassword: values.currentPassword,
        newPassword: values.newPassword,
        confirmPassword: values.confirmPassword,
      });

      if (response.success) {
        toast.success("Đổi mật khẩu thành công.");
        passwordForm.reset();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể đổi mật khẩu.");
      } else {
        toast.error("Không thể đổi mật khẩu.");
      }
    }
  };

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-foreground">
          Hồ sơ &amp; Bảo mật tài khoản
        </h1>
        <p className="text-sm text-muted-foreground mt-1">
          Quản lý thông tin liên hệ cá nhân và thay đổi mật khẩu đăng nhập
        </p>
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
        {/* Thẻ 1: Thông tin cá nhân */}
        <Card className="border-border shadow-sm">
          <CardHeader>
            <div className="flex items-center justify-between gap-2">
              <div className="flex items-center gap-2.5">
                <div className="flex h-9 w-9 items-center justify-center rounded-lg bg-accent text-primary">
                  <UserRound className="h-4 w-4" />
                </div>
                <div>
                  <CardTitle className="text-base">Thông tin cá nhân</CardTitle>
                  <CardDescription className="text-xs">
                    Cập nhật họ tên và số điện thoại liên hệ của bạn
                  </CardDescription>
                </div>
              </div>
              <Badge variant="info">{getRoleBadgeText(user?.role)}</Badge>
            </div>
          </CardHeader>

          <CardContent>
            <form
              onSubmit={profileForm.handleSubmit(onUpdateProfile)}
              className="space-y-4"
              noValidate
            >
              <div className="space-y-1.5">
                <label className="text-xs font-medium text-foreground">
                  Địa chỉ Email (không thể thay đổi)
                </label>
                <Input
                  value={user?.email ?? ""}
                  readOnly
                  disabled
                  className="h-11 bg-muted/60 text-muted-foreground"
                />
              </div>

              <div className="space-y-1.5">
                <label htmlFor="profile-fullname" className="text-xs font-medium text-foreground">
                  Họ và tên
                </label>
                <Input
                  id="profile-fullname"
                  className="h-11"
                  {...profileForm.register("fullName")}
                />
                {profileForm.formState.errors.fullName && (
                  <p className="text-xs font-medium text-destructive">
                    {profileForm.formState.errors.fullName.message}
                  </p>
                )}
              </div>

              <div className="space-y-1.5">
                <label htmlFor="profile-phone" className="text-xs font-medium text-foreground">
                  Số điện thoại
                </label>
                <Input
                  id="profile-phone"
                  type="tel"
                  className="h-11 tabular-nums"
                  {...profileForm.register("phoneNumber")}
                />
                {profileForm.formState.errors.phoneNumber && (
                  <p className="text-xs font-medium text-destructive">
                    {profileForm.formState.errors.phoneNumber.message}
                  </p>
                )}
              </div>

              <Button
                type="submit"
                disabled={profileForm.formState.isSubmitting}
                className="w-full sm:w-auto min-h-[44px] gap-2"
              >
                {profileForm.formState.isSubmitting ? (
                  <Loader2 className="h-4 w-4 animate-spin" />
                ) : (
                  <Save className="h-4 w-4" />
                )}
                Lưu thông tin
              </Button>
            </form>
          </CardContent>
        </Card>

        {/* Thẻ 2: Đổi mật khẩu */}
        <Card className="border-border shadow-sm">
          <CardHeader>
            <div className="flex items-center justify-between gap-2">
              <div className="flex items-center gap-2.5">
                <div className="flex h-9 w-9 items-center justify-center rounded-lg bg-accent text-primary">
                  <KeyRound className="h-4 w-4" />
                </div>
                <div>
                  <CardTitle className="text-base">Đổi mật khẩu</CardTitle>
                  <CardDescription className="text-xs">
                    Xác thực mật khẩu hiện tại trước khi thiết lập mật khẩu mới
                  </CardDescription>
                </div>
              </div>
              <button
                type="button"
                onClick={() => setShowPasswords((prev) => !prev)}
                className="inline-flex items-center gap-1 rounded-md px-2.5 py-1.5 text-xs font-medium text-muted-foreground hover:bg-muted hover:text-foreground"
              >
                {showPasswords ? <EyeOff className="h-3.5 w-3.5" /> : <Eye className="h-3.5 w-3.5" />}
                <span>{showPasswords ? "Ẩn" : "Hiện"}</span>
              </button>
            </div>
          </CardHeader>

          <CardContent>
            <form
              onSubmit={passwordForm.handleSubmit(onChangePassword)}
              className="space-y-4"
              noValidate
            >
              <div className="space-y-1.5">
                <label htmlFor="current-password" className="text-xs font-medium text-foreground">
                  Mật khẩu hiện tại
                </label>
                <Input
                  id="current-password"
                  type={showPasswords ? "text" : "password"}
                  autoComplete="current-password"
                  placeholder="Nhập mật khẩu đang dùng"
                  className="h-11"
                  {...passwordForm.register("currentPassword")}
                />
                {passwordForm.formState.errors.currentPassword && (
                  <p className="text-xs font-medium text-destructive">
                    {passwordForm.formState.errors.currentPassword.message}
                  </p>
                )}
              </div>

              <div className="space-y-1.5">
                <label htmlFor="new-password" className="text-xs font-medium text-foreground">
                  Mật khẩu mới
                </label>
                <Input
                  id="new-password"
                  type={showPasswords ? "text" : "password"}
                  autoComplete="new-password"
                  placeholder="Ít nhất 8 ký tự"
                  className="h-11"
                  {...passwordForm.register("newPassword")}
                />
                {passwordForm.formState.errors.newPassword && (
                  <p className="text-xs font-medium text-destructive">
                    {passwordForm.formState.errors.newPassword.message}
                  </p>
                )}
              </div>

              <div className="space-y-1.5">
                <label htmlFor="confirm-password" className="text-xs font-medium text-foreground">
                  Xác nhận mật khẩu mới
                </label>
                <Input
                  id="confirm-password"
                  type={showPasswords ? "text" : "password"}
                  autoComplete="new-password"
                  placeholder="Nhập lại mật khẩu mới"
                  className="h-11"
                  {...passwordForm.register("confirmPassword")}
                />
                {passwordForm.formState.errors.confirmPassword && (
                  <p className="text-xs font-medium text-destructive">
                    {passwordForm.formState.errors.confirmPassword.message}
                  </p>
                )}
              </div>

              <Button
                type="submit"
                disabled={passwordForm.formState.isSubmitting}
                className="w-full sm:w-auto min-h-[44px] gap-2"
              >
                {passwordForm.formState.isSubmitting ? (
                  <Loader2 className="h-4 w-4 animate-spin" />
                ) : (
                  <KeyRound className="h-4 w-4" />
                )}
                Cập nhật mật khẩu
              </Button>
            </form>
          </CardContent>
        </Card>
      </div>
    </div>
  );
}
