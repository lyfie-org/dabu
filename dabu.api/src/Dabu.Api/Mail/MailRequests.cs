using System.ComponentModel.DataAnnotations;
using Dabu.Core.Mail;

namespace Dabu.Api.Mail;

public sealed record MailRequest(
    [Required, StringLength(253, MinimumLength = 1)] string Host,
    [Range(1, 65535)] int Port,
    MailSecurity Security,
    [Required, StringLength(320, MinimumLength = 1)] string UserName,
    [StringLength(500)] string? Password,
    [StringLength(200)] string? Folder);

public sealed record PlaceRequest([Required, StringLength(64)] string FormatId, [Required, StringLength(8)] string Hint, Guid AccountId);
