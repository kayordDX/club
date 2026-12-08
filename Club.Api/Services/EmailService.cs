using System.Text.Json;
using Club.Data;
using Club.Entities;
using Club.Jobs;
using Club.Models;
using JobMaster.Abstractions;

namespace Club.Services;

public interface IEmailService
{
    Task EnqueueEmailAsync(
        List<EmailTarget> to,
        string subject,
        string message,
        List<EmailTarget>? cc = null,
        List<EmailTarget>? bcc = null,
        bool isHtml = true,
        string? replyTo = null,
        CancellationToken cancellationToken = default
    );
}

public class EmailService(AppDbContext dbContext, IJobMasterScheduler jobs) : IEmailService
{
    public async Task EnqueueEmailAsync(
        List<EmailTarget> to,
        string subject,
        string message,
        List<EmailTarget>? cc = null,
        List<EmailTarget>? bcc = null,
        bool isHtml = true,
        string? replyTo = null,
        CancellationToken cancellationToken = default
    )
    {
        var payload = new EmailPayload(to, cc, bcc, isHtml, replyTo);

        await dbContext.EmailLog.AddAsync(
            new EmailLog
            {
                Payload = JsonSerializer.Serialize(payload),
                Subject = subject,
                Message = message,
            },
            cancellationToken
        );

        await dbContext.SaveChangesAsync(cancellationToken);

        await jobs.OnceNowAsync<EmailJobHandler>();
    }
}
