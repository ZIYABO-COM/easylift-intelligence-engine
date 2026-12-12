using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Extensions;
using EasyLift.Domain.Enums;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P05: in-memory ERP facts of the EL-S11 / EL-T30 oracle cases (contracts/order-extension-v1/fixtures/
/// EL-S11_oracle_cases.json), with the same IDs as integration/db/postgres/28_test_fixtures_p05_extension.sql.
/// Stored dates are UTC midnight, so the UAE business date is the same calendar day.
/// </summary>
internal static class ExtensionTestFacts
{
    public static readonly DateOnly Assessment = new(2026, 12, 20);
    public static readonly DateTime AssessedAt = new(2026, 12, 20, 6, 0, 0, DateTimeKind.Utc);
    public static readonly DateTime Created = new(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc);
    public static readonly Guid CorrelationId = Guid.Parse("5e1f0c2a-7b3d-4c9e-8f21-0a1b2c3d4e51");
    public static readonly Guid Supplier = Guid.Parse("90000000-0000-4000-8000-000000000001");
    public static readonly DateOnly Proposed = new(2027, 2, 15);

    public static Guid G(string prefix, int n) => Guid.Parse($"{prefix}-0000-4000-8000-{n:D12}");
    public static Guid OrderId(int n) => G("f5400000", n);
    public static Guid UnitId(int n) => G("f5300000", n);
    public static Guid CategoryId(int n) => G("f5200000", n);
    public static DateTime U(int y, int m, int d) => new(y, m, d, 0, 0, 0, DateTimeKind.Utc);

    public static EquipmentSnapshot Unit(int n, string code, int category, EquipmentStatus status,
        VehicleSourceType source = VehicleSourceType.Own, string? plate = null)
        => new(UnitId(n), code, code + " unit", CategoryId(category), source, status, true)
        {
            SourceSupplierId = source == VehicleSourceType.Supplier ? Supplier : null,
            PlateNumber = plate
        };

    public static OrderTermsSnapshot Order(int n, RentalOrderStatus status, DateTime? start, DateTime? end, Guid? unit)
        => new(OrderId(n), $"TP5-RO-{n:D2}", G("f5100000", 1), status, RateBasis.Monthly, start, end, Created, null,
            new[] { new OrderTermLineSnapshot(G("f5500000", n), 1, unit, 1m, 41000m + n, 5m, $"TP5 monthly unit line (RO-{n:D2})") });

    public static OrderCommitmentSnapshot Commit(int orderNumber, RentalOrderStatus status, Guid unit, DateTime? start, DateTime? end)
        => new(G("f5500000", orderNumber), OrderId(orderNumber), $"TP5-RO-{orderNumber:D2}", status, unit, start, end, end);

    public static MobilizationSnapshot Mob(int n, Guid unit, Guid? order, DateTime mobilized, DateTime? demobilized, MobilizationStatus status)
        => new(G("f5600000", n), unit, order, mobilized, demobilized, status);

    public static SubRentalSnapshot SubRental(int n, Guid order, string plate, DateTime start, DateTime end, int category)
        => new(G("f5900000", n), $"TP5-SR-{n:D2}", Supplier, SubRentalOrderStatus.Confirmed, start, end, null, null,
            null, null, order, CategoryId(category), plate, false, 1m);

    /// <summary>The facts the preview would read for one order (own order line included in the commitments, as the P01 read returns it).</summary>
    public static ExtensionFacts Facts(
        OrderTermsSnapshot order, EquipmentSnapshot? unit,
        IEnumerable<EquipmentSnapshot>? categoryOwned = null,
        IEnumerable<OrderCommitmentSnapshot>? others = null,
        IEnumerable<MobilizationSnapshot>? open = null,
        IEnumerable<MobilizationSnapshot>? completed = null,
        IEnumerable<MobilizationSnapshot>? thisOrder = null,
        IReadOnlyList<SubRentalSnapshot>? subRentals = null)
    {
        var commitments = new List<OrderCommitmentSnapshot>();
        if (unit is not null && order.Status is not (RentalOrderStatus.Cancelled or RentalOrderStatus.Closed))
            commitments.Add(new OrderCommitmentSnapshot(order.Lines[0].Id, order.Id, order.OrderNumber, order.Status, unit.Id,
                order.RentalStartDateUtc, order.RentalEndDateUtc, order.RentalEndDateUtc));
        commitments.AddRange((others ?? Array.Empty<OrderCommitmentSnapshot>())
            .Where(c => c.OrderStatus is not (RentalOrderStatus.Cancelled or RentalOrderStatus.Closed)));   // as the P01 read
        var owned = (categoryOwned ?? Array.Empty<EquipmentSnapshot>()).ToList();
        if (unit is not null && unit.IsOwned) owned.Insert(0, unit);
        return new ExtensionFacts(order, order.RentalEndDateUtc, unit is null ? Array.Empty<EquipmentSnapshot>() : new[] { unit },
            owned, commitments, (open ?? Array.Empty<MobilizationSnapshot>()).ToList(),
            (completed ?? Array.Empty<MobilizationSnapshot>()).ToList(), (thisOrder ?? Array.Empty<MobilizationSnapshot>()).ToList(),
            subRentals ?? Array.Empty<SubRentalSnapshot>());
    }

    private static OrderTermsSnapshot Own(int n, int unit) => Order(n, RentalOrderStatus.Active, U(2027, 1, 1), U(2027, 1, 31), UnitId(unit));

    /// <summary>The oracle cases with database rows (C01 - C15).</summary>
    public static ExtensionFacts Case(string id)
    {
        switch (id)
        {
            case "C01":
            {
                var o = Order(1, RentalOrderStatus.Active, U(2026, 11, 1), U(2027, 1, 31), UnitId(1));
                var u = Unit(1, "TP5-U01", 1, EquipmentStatus.Rented);
                return Facts(o, u, new[] { Unit(101, "TP5-U01R", 1, EquipmentStatus.Available) },
                    new[] { Commit(2, RentalOrderStatus.Confirmed, u.Id, U(2027, 2, 10), U(2027, 2, 28)) },
                    open: new[] { Mob(1, u.Id, o.Id, U(2026, 11, 1), null, MobilizationStatus.Mobilized) },
                    thisOrder: new[] { Mob(1, u.Id, o.Id, U(2026, 11, 1), null, MobilizationStatus.Mobilized) });
            }
            case "C02": return Simple(3, 2, Commit(4, RentalOrderStatus.Draft, UnitId(2), U(2027, 2, 10), U(2027, 2, 28)));
            case "C03": return Simple(5, 3, Commit(6, RentalOrderStatus.Confirmed, UnitId(3), U(2027, 2, 16), U(2027, 2, 28)));
            case "C04": return Simple(7, 4, Commit(8, RentalOrderStatus.Confirmed, UnitId(4), U(2027, 2, 15), U(2027, 2, 28)));
            case "C05": return Simple(9, 5, Commit(10, RentalOrderStatus.Cancelled, UnitId(5), U(2027, 2, 10), U(2027, 2, 28)));
            case "C06": return Simple(11, 6, Commit(12, RentalOrderStatus.Returned, UnitId(6), U(2026, 11, 1), U(2026, 11, 20)));
            case "C07":
                return Facts(Own(13, 7), Unit(7, "TP5-U07", 7, EquipmentStatus.Rented),
                    open: new[] { Mob(7, UnitId(7), null, U(2027, 1, 3), null, MobilizationStatus.Mobilized) });
            case "C08":
            case "C09":
            {
                var (n, unit, end) = id == "C08" ? (15, 8, U(2027, 1, 31)) : (16, 9, U(2027, 2, 20));
                var plate = $"TP5-PLT-{unit:D2}";
                var u = Unit(unit, $"TP5-U{unit:D2}", unit, EquipmentStatus.Rented, VehicleSourceType.Supplier, plate);
                return Facts(Own(n, unit), u, subRentals: new[] { SubRental(unit, OrderId(n), plate, U(2027, 1, 1), end, unit) });
            }
            case "C10":
                return Facts(Own(17, 10), Unit(10, "TP5-U10", 10, EquipmentStatus.Rented),
                    new[] { Unit(110, "TP5-U10R", 10, EquipmentStatus.Available) },
                    new[]
                    {
                        Commit(18, RentalOrderStatus.Confirmed, UnitId(10), U(2027, 2, 10), U(2027, 2, 28)),
                        Commit(19, RentalOrderStatus.Confirmed, UnitId(110), U(2027, 2, 12), U(2027, 2, 20))
                    });
            case "C11": return Facts(Order(20, RentalOrderStatus.Draft, U(2027, 1, 1), U(2027, 1, 31), UnitId(11)), Unit(11, "TP5-U11", 11, EquipmentStatus.Available));
            case "C12": return Facts(Order(21, RentalOrderStatus.Returned, U(2027, 1, 1), U(2027, 1, 31), UnitId(12)), Unit(12, "TP5-U12", 12, EquipmentStatus.Available));
            case "C13": return Facts(Order(22, RentalOrderStatus.Active, U(2027, 1, 1), U(2027, 1, 31), null), null);
            case "C14":
                return Facts(Own(23, 14), Unit(14, "TP5-U14", 14, EquipmentStatus.Rented),
                    others: new[] { Commit(24, RentalOrderStatus.Returned, UnitId(14), U(2026, 11, 1), U(2026, 11, 20)) },
                    open: new[] { Mob(14, UnitId(14), OrderId(23), U(2027, 1, 1), null, MobilizationStatus.Mobilized) },
                    thisOrder: new[] { Mob(14, UnitId(14), OrderId(23), U(2027, 1, 1), null, MobilizationStatus.Mobilized) });
            case "C15":
                return Facts(Own(25, 15), Unit(15, "TP5-U15", 15, EquipmentStatus.Rented),
                    others: new[] { Commit(26, RentalOrderStatus.Returned, UnitId(15), U(2026, 11, 1), U(2026, 11, 20)) },
                    completed: new[] { Mob(15, UnitId(15), OrderId(26), U(2026, 11, 1), U(2026, 11, 20), MobilizationStatus.Demobilized) });
            default: throw new ArgumentException(id);
        }

        ExtensionFacts Simple(int n, int unit, OrderCommitmentSnapshot other)
            => Facts(Own(n, unit), Unit(unit, $"TP5-U{unit:D2}", unit, EquipmentStatus.Rented), others: new[] { other });
    }

    public static (ExtensionScenario Scenario, BuiltExtensionInput? Built) Build(ExtensionFacts facts, DateOnly? proposed = null)
    {
        var scenario = ExtensionScenarioBuilder.Build(facts.Order, facts.PlannedReturnDateUtc, proposed ?? Proposed);
        return (scenario, scenario.IsAssessable
            ? ExtensionInputBuilder.Build(facts, scenario, Assessment, AssessedAt, CorrelationId)
            : null);
    }
}
