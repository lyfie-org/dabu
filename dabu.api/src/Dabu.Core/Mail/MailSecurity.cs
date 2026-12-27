using System.Text.Json.Serialization;

namespace Dabu.Core.Mail;

[JsonConverter(typeof(JsonStringEnumConverter<MailSecurity>))]
public enum MailSecurity
{
    Tls,
    StartTls,
    None,
}
