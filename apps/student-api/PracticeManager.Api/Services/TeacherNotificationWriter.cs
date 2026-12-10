using Microsoft.EntityFrameworkCore;
using PracticeManager.Api.Data;

namespace PracticeManager.Api.Services;

/// <summary>
/// Writes teacher notifications directly into the shared staff schema when the
/// student service is running in shared-database mode. In standalone mode the
/// external event synchronizer owns this responsibility.
/// </summary>
public sealed class TeacherNotificationWriter(AppDbContext db, IConfiguration configuration)
{
    private readonly bool _shared = string.Equals(
        configuration["Database:Mode"], "shared", StringComparison.OrdinalIgnoreCase);

    public async Task WriteForParticipantAsync(
        Guid participantId,
        string title,
        string message,
        string link,
        CancellationToken cancellationToken = default)
    {
        if (!_shared) return;

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO teacher_notifications (id, user_id, title, message, link, is_read, created_at)
            SELECT gen_random_uuid(), u.id, {title}, {message}, {link}, false, now()
            FROM users u
            JOIN practices p ON p.teacher_id = u.teacher_id
            JOIN practice_participants pp ON pp.practice_id = p.id
            WHERE pp.id = {participantId}
            """, cancellationToken);
    }
}
