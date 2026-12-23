using FluentValidation;
using MBHMS.Application.Features.Rooms.DTOs;
using MBHMS.Domain.Enums;

namespace MBHMS.Application.Features.Rooms.Validators;

public class CreateRoomRequestValidator : AbstractValidator<CreateRoomRequestDto>
{
    public CreateRoomRequestValidator()
    {
        RuleFor(x => x.BuildingId)
            .NotEmpty().WithMessage("Vui lòng chọn dãy trọ.");

        RuleFor(x => x.Floor)
            .InclusiveBetween(1, 99).WithMessage("Số tầng hợp lệ từ 1 đến 99.")
            .When(x => x.Floor.HasValue);

        RuleFor(x => x.RoomNumber)
            .MaximumLength(20).WithMessage("Mã phòng không được vượt quá 20 ký tự.")
            .When(x => !string.IsNullOrWhiteSpace(x.RoomNumber));

        RuleFor(x => x.AreaSquareMeters)
            .GreaterThan(0).WithMessage("Diện tích phòng phải lớn hơn 0 m².")
            .LessThanOrEqualTo(999.99m).WithMessage("Diện tích phòng không hợp lệ.");

        RuleFor(x => x.BasePrice)
            .GreaterThanOrEqualTo(0).WithMessage("Giá thuê cơ bản không được âm.");

        RuleFor(x => x.RoomType)
            .NotEmpty().WithMessage("Vui lòng chọn loại phòng.")
            .Must(v => Enum.TryParse<RoomType>(v, ignoreCase: true, out _))
            .WithMessage("Loại phòng chỉ hỗ trợ SINGLE (Đơn), DOUBLE (Đôi) hoặc FAMILY (Gia đình).");

        RuleFor(x => x.MaxOccupants)
            .Must(v => v is 1 or 2 or 4)
            .WithMessage("Sức chứa tối đa hợp lệ là 1 (Đơn), 2 (Đôi) hoặc 4 (Gia đình).");

        RuleFor(x => x.Status)
            .NotEmpty().WithMessage("Vui lòng chọn trạng thái phòng.")
            .Must(v => Enum.TryParse<RoomStatus>(v, ignoreCase: true, out _))
            .WithMessage("Trạng thái phòng chỉ hỗ trợ EMPTY, OCCUPIED, DEPOSITED hoặc MAINTENANCE.");
    }
}

public class UpdateRoomRequestValidator : AbstractValidator<UpdateRoomRequestDto>
{
    public UpdateRoomRequestValidator()
    {
        RuleFor(x => x.BuildingId)
            .NotEmpty().WithMessage("Vui lòng chọn dãy trọ.");

        RuleFor(x => x.RoomNumber)
            .NotEmpty().WithMessage("Vui lòng nhập mã / số phòng.")
            .MaximumLength(20).WithMessage("Mã phòng không được vượt quá 20 ký tự.");

        RuleFor(x => x.AreaSquareMeters)
            .GreaterThan(0).WithMessage("Diện tích phòng phải lớn hơn 0 m².")
            .LessThanOrEqualTo(999.99m).WithMessage("Diện tích phòng không hợp lệ.");

        RuleFor(x => x.BasePrice)
            .GreaterThanOrEqualTo(0).WithMessage("Giá thuê cơ bản không được âm.");

        RuleFor(x => x.RoomType)
            .NotEmpty().WithMessage("Vui lòng chọn loại phòng.")
            .Must(v => Enum.TryParse<RoomType>(v, ignoreCase: true, out _))
            .WithMessage("Loại phòng chỉ hỗ trợ SINGLE (Đơn), DOUBLE (Đôi) hoặc FAMILY (Gia đình).");

        RuleFor(x => x.MaxOccupants)
            .Must(v => v is 1 or 2 or 4)
            .WithMessage("Sức chứa tối đa hợp lệ là 1 (Đơn), 2 (Đôi) hoặc 4 (Gia đình).");

        RuleFor(x => x.Status)
            .NotEmpty().WithMessage("Vui lòng chọn trạng thái phòng.")
            .Must(v => Enum.TryParse<RoomStatus>(v, ignoreCase: true, out _))
            .WithMessage("Trạng thái phòng chỉ hỗ trợ EMPTY, OCCUPIED, DEPOSITED hoặc MAINTENANCE.");
    }
}

public class UpdateRoomStatusRequestValidator : AbstractValidator<UpdateRoomStatusRequestDto>
{
    public UpdateRoomStatusRequestValidator()
    {
        RuleFor(x => x.Status)
            .NotEmpty().WithMessage("Vui lòng chọn trạng thái phòng.")
            .Must(v => Enum.TryParse<RoomStatus>(v, ignoreCase: true, out _))
            .WithMessage("Trạng thái phòng chỉ hỗ trợ EMPTY, OCCUPIED, DEPOSITED hoặc MAINTENANCE.");
    }
}
