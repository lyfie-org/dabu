using System.ComponentModel.DataAnnotations;

namespace Dabu.Api.Statements;

public sealed record StatementRequest(Guid Id, DateOnly On, [Required, StringLength(32)] string Closing);
