using System.ComponentModel.DataAnnotations;

namespace UretimTakibi.Web.Models;

public sealed class LoginForm
{
    [Required, StringLength(128)]
    public string UserName { get; set; } = "";

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public sealed class MaterialForm
{
    public Guid MaterialId { get; set; }
    public Guid? ExpectedPartLotId { get; set; }
    public Guid RequestId { get; set; }
}

public sealed class ReportForm
{
    public Guid PartLotId { get; set; }
    public Guid RequestId { get; set; }

    [Required]
    public int? Good { get; set; }

    [Required]
    public int? Scrap { get; set; }
}
