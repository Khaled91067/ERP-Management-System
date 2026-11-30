namespace ERP.Application.Features.Notifications.DTOs;

using System;

public sealed record NotificationDto(
    int Id,
    string Type,
    string Title,
    string Message,
    string? ActionRoute,
    string? ReferenceKey,
    bool IsRead,
    DateTime? ReadAt,
    DateTime CreatedAt);
