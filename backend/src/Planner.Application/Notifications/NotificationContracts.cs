using Planner.Application.Bills;
using Planner.Application.Export;
using Planner.Domain.Entities;

namespace Planner.Application.Notifications;

public sealed record NotificationDto(Guid Id, string Tipe, string Judul, string Pesan, string? Link, bool Dibaca, DateTimeOffset Dibuat);

public sealed record NotificationListDto(IReadOnlyList<NotificationDto> Items, int BelumDibaca, IReadOnlyList<OverdueBillDto> Terlambat);

public sealed record UnreadCountDto(int BelumDibaca, int Terlambat);

public sealed record NotificationDraft(Guid UserId, NotificationTipe Tipe, string Judul, string Pesan, Guid? JoinPlanId);

// Every notification text is built here so the wording stays in one place. Names are display names, never emails.
public static class NotificationTexts
{
    public static string PlanLabel(JoinPlan plan) =>
        string.IsNullOrWhiteSpace(plan.Emoji) ? plan.Nama : $"{plan.Emoji} {plan.Nama}";

    public static NotificationDraft Undangan(Guid userId, JoinPlan plan, string inviter) =>
        new(userId, NotificationTipe.JpUndangan, "Undangan Join Plan", $"{inviter} mengundang kamu ke {PlanLabel(plan)}.", plan.Id);

    public static NotificationDraft Gabung(Guid userId, JoinPlan plan, string name) =>
        new(userId, NotificationTipe.JpGabung, "Anggota baru", $"{name} bergabung ke {PlanLabel(plan)}.", plan.Id);

    public static NotificationDraft Keluar(Guid userId, JoinPlan plan, string name) =>
        new(userId, NotificationTipe.JpKeluar, "Anggota keluar", $"{name} keluar dari {PlanLabel(plan)}.", plan.Id);

    public static NotificationDraft DikeluarkanSelf(Guid userId, JoinPlan plan, long returned) =>
        new(userId, NotificationTipe.JpDikeluarkan, "Kamu dikeluarkan", $"Kamu dikeluarkan dari {PlanLabel(plan)}.{Returned(returned)}", null);

    public static NotificationDraft DikeluarkanOther(Guid userId, JoinPlan plan, string name) =>
        new(userId, NotificationTipe.JpDikeluarkan, "Anggota dikeluarkan", $"{name} dikeluarkan dari {PlanLabel(plan)}.", plan.Id);

    public static NotificationDraft Entry(Guid userId, JoinPlan plan, string name, SavingsTipe tipe, long nominal) => tipe == SavingsTipe.Setor
        ? new(userId, NotificationTipe.JpSetor, "Setoran baru", $"{name} setor {MarkdownFormat.Rupiah(nominal)} ke {PlanLabel(plan)}.", plan.Id)
        : new(userId, NotificationTipe.JpTarik, "Penarikan", $"{name} tarik {MarkdownFormat.Rupiah(nominal)} dari {PlanLabel(plan)}.", plan.Id);

    public static NotificationDraft Tercapai(Guid userId, JoinPlan plan) =>
        new(userId, NotificationTipe.JpTercapai, "Target tercapai \U0001F389", $"{PlanLabel(plan)} mencapai target {MarkdownFormat.Rupiah(plan.Target)}.", plan.Id);

    public static NotificationDraft Diubah(Guid userId, JoinPlan plan, string label, string owner, IReadOnlyList<string> changes) =>
        new(userId, NotificationTipe.JpDiubah, "Join Plan diubah", $"{owner} mengubah {label}: {string.Join(", ", changes)}.", plan.Id);

    public static NotificationDraft Dihapus(Guid userId, JoinPlan plan, string owner, long returned) =>
        new(userId, NotificationTipe.JpDihapus, "Join Plan dihapus", $"{owner} menghapus {PlanLabel(plan)}.{Returned(returned)}", plan.Id);

    private static string Returned(long amount) =>
        amount > 0 ? $" Saldo {MarkdownFormat.Rupiah(amount)} dikembalikan ke saldo utama." : "";
}
