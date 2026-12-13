using NetTopologySuite.Geometries;
using Nutrition.Domain.Enums;

namespace Nutrition.Domain.Entities;

public class Restaurant
{
    public Guid Id { get; set; }
    public Guid? OwnerUserId { get; set; }
    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? DescriptionEn { get; set; }
    public string? DescriptionAr { get; set; }
    public string CityArea { get; set; } = string.Empty;
    public string AddressLine { get; set; } = string.Empty;

    /// <summary>
    /// WGS84 geography point (SRID 4326). Always construct as new Point(longitude, latitude) { SRID = 4326 }.
    /// </summary>
    public Point Location { get; set; } = null!;

    public string? Phone { get; set; }
    public Guid? ImageFileId { get; set; }
    public ApprovalStatus ApprovalStatus { get; set; } = ApprovalStatus.Pending;
    public string? RejectionReason { get; set; }
    public Guid? ApprovedByAdminId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
