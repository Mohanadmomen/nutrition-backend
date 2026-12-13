using Nutrition.Application.Auth;

namespace Nutrition.Application.Legal;

public interface IPrivacyPolicyService
{
    PrivacyPolicyDto GetPrivacyPolicy(string locale);
}

public sealed class PrivacyPolicyService : IPrivacyPolicyService
{
    private static readonly DateTime PolicyUpdatedUtc = new(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc);

    public PrivacyPolicyDto GetPrivacyPolicy(string locale)
    {
        var normalized = locale.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "en" : "ar";

        if (normalized == "en")
        {
            return new PrivacyPolicyDto(
                "en",
                "Privacy Policy & Health Data Protection",
                PolicyUpdatedUtc,
                [
                    new(
                        "1. Data We Collect",
                        "We collect your account details (full name, email address, preferred language, and optional city/area), session bookings, and—when you choose to use tracking—your private weight, water intake, and meal logs."),
                    new(
                        "2. Private Documents & Payment Proofs",
                        "Doctor medical licenses and patient payment transfer screenshots are stored as private files outside public web folders and are accessible only to authorized platform administrators and the file owner."),
                    new(
                        "3. How Health Data Is Protected",
                        "Your personal weight, water, and meal logs are strictly isolated to your account. Nutritionists and restaurant owners cannot view your private health logs."),
                    new(
                        "4. In-App Account Deletion",
                        "You may permanently delete your account from Settings after confirming your password. Personal health logs and device tokens are permanently removed and your profile details are anonymized, while financial booking and ledger records are retained in anonymized form for accounting compliance.")
                ]);
        }

        return new PrivacyPolicyDto(
            "ar",
            "سياسة الخصوصية وحماية البيانات الصحية",
            PolicyUpdatedUtc,
            [
                new(
                    "1. البيانات التي نجمعها",
                    "نجمع بيانات حسابك الأساسية (الاسم الكامل، البريد الإلكتروني، اللغة المفضلة، والمنطقة الاختيارية)، وبيانات حجز الجلسات، وعند استخدامك لأدوات المتابعة نحفظ سجلات الوزن وشرب المياه والوجبات بشكل خاص."),
                new(
                    "2. المستندات الخاصة وإيصالات الدفع",
                    "تُحفظ تراخيص الأطباء وإيصالات التحويل البنكي أو إنستا باي وفودافون كاش كملفات خاصة خارج المجلدات العامة، ولا يمكن الوصول إليها إلا من قِبل الإدارة المخوّلة أو صاحب الملف فقط."),
                new(
                    "3. حماية بياناتك الصحية",
                    "سجلات الوزن والمياه والوجبات معزولة تماماً لحسابك الشخصي فقط، ولا يستطيع الأطباء أو أصحاب المطاعم الاطلاع على سجلاتك الصحية الخاصة."),
                new(
                    "4. حذف الحساب من داخل التطبيق",
                    "يمكنك حذف حسابك نهائياً من صفحة الإعدادات بعد تأكيد كلمة المرور. يتم حذف سجلاتك الصحية ورموز الإشعارات نهائياً وإزالة بياناتك الشخصية، مع الاحتفاظ بالسجلات المالية والمحاسبية دون هوية شخصية التزاماً بالمتطلبات القانونية.")
            ]);
    }
}
