using CourtBooking.Application.Abstractions.Authentication;
using CourtBooking.Application.Data;
using CourtBooking.Application.Messaging;
using CourtBooking.Domain.Entities.Matches;
using CourtBooking.Domain.Enums;
using CourtBooking.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CourtBooking.Application.Features.V1.Matches.Commands.JoinMatch;

public sealed class JoinMatchCommandHandler(
    IApplicationDbContext dbContext,
    IUserContext userContext) : ICommandHandler<JoinMatchCommand, Guid>
{
    public async Task<Result<Guid>> Handle(JoinMatchCommand request, CancellationToken cancellationToken)
    {
        var playerId = userContext.UserId;

        var match = await dbContext.SocialMatches
            .Include(m => m.Order)
            .Include(m => m.Participants)
            .FirstOrDefaultAsync(m => m.Id == request.MatchId, cancellationToken);

        if (match == null)
        {
            return Result.Failure<Guid>(new NotFoundError("SocialMatch", request.MatchId));
        }

        // 1. Kiểm tra đơn đặt sân gốc còn hiệu lực (Confirmed) và chưa quá giờ kết thúc
        if (match.Order != null && match.Order.Status != OrderStatus.Confirmed)
        {
            return Result.Failure<Guid>(new ConflictError("Kèo giao lưu này đã kết thúc hoặc đơn đặt sân không còn hiệu lực."));
        }

        var nowVn = DateTime.UtcNow.AddHours(7);
        var matchEndDateTime = match.Date.ToDateTime(match.EndTime);
        if (matchEndDateTime < nowVn)
        {
            return Result.Failure<Guid>(new ConflictError("Kèo giao lưu này đã kết thúc, không thể tham gia."));
        }

        // 2. Kiểm tra trạng thái slot kèo
        if (match.AvailableSlots <= 0)
        {
            return Result.Failure<Guid>(new ConflictError("Kèo giao lưu đã đủ người hoặc không còn nhận thêm thành viên."));
        }

        // 2. Không cho chủ kèo tự join
        if (match.HostId == playerId)
        {
            return Result.Failure<Guid>(new ConflictError("Bạn là người tạo kèo này, không thể gửi yêu cầu tham gia."));
        }

        // 3. Kiểm tra xem người chơi đã có trong danh sách chưa
        var existingParticipant = match.Participants
            .FirstOrDefault(p => p.PlayerId == playerId);

        if (existingParticipant != null)
        {
            if (existingParticipant.Status == ParticipantStatus.Confirmed)
            {
                return Result.Failure<Guid>(new ConflictError("Bạn đã là thành viên chính thức của kèo này."));
            }
            if (existingParticipant.Status == ParticipantStatus.PendingApproval)
            {
                return Result.Failure<Guid>(new ConflictError("Yêu cầu tham gia của bạn đang chờ chủ phòng xét duyệt."));
            }

            // Nếu trước đó đã hủy hoặc bị từ chối, cập nhật lại trạng thái mới
            existingParticipant.Status = match.ApprovalMode == 0
                ? ParticipantStatus.Confirmed
                : ParticipantStatus.PendingApproval;
            existingParticipant.JoinedAt = DateTime.UtcNow;

            if (match.ApprovalMode == 0)
            {
                match.AvailableSlots -= 1;
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            return Result<Guid>.Success(existingParticipant.Id);
        }

        // 4. Khởi tạo người tham gia mới
        var participantStatus = match.ApprovalMode == 0
            ? ParticipantStatus.Confirmed
            : ParticipantStatus.PendingApproval;

        var participant = new MatchParticipant
        {
            Id = Guid.CreateVersion7(),
            MatchId = match.Id,
            PlayerId = playerId,
            Status = participantStatus,
            JoinedAt = DateTime.UtcNow
        };

        if (match.ApprovalMode == 0)
        {
            match.AvailableSlots -= 1;
        }

        match.Participants.Add(participant);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result<Guid>.Success(participant.Id);
    }
}
