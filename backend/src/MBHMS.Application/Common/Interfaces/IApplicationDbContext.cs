using MBHMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace MBHMS.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<User> Users { get; }
    DbSet<Building> Buildings { get; }
    DbSet<Room> Rooms { get; }
    DbSet<RoomImage> RoomImages { get; }
    DbSet<ViewingRequest> ViewingRequests { get; }
    DbSet<Tenant> Tenants { get; }
    DbSet<Contract> Contracts { get; }
    DbSet<ContractMember> ContractMembers { get; }
    DbSet<ElectricityReading> ElectricityReadings { get; }
    DbSet<UtilityPriceSetting> UtilityPriceSettings { get; }
    DbSet<Invoice> Invoices { get; }
    DbSet<InvoiceExtraFee> InvoiceExtraFees { get; }
    DbSet<PaymentTransaction> PaymentTransactions { get; }
    DbSet<Ticket> Tickets { get; }
    DbSet<TicketComment> TicketComments { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<AuditLog> AuditLogs { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
