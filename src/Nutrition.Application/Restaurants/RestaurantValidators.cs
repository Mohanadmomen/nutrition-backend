using FluentValidation;

namespace Nutrition.Application.Restaurants;

public sealed class UpsertRestaurantRequestValidator : AbstractValidator<UpsertRestaurantRequest>
{
    public UpsertRestaurantRequestValidator()
    {
        RuleFor(x => x.NameEn).NotEmpty().MinimumLength(2).MaximumLength(150);
        RuleFor(x => x.NameAr).NotEmpty().MinimumLength(2).MaximumLength(150);
        RuleFor(x => x.DescriptionEn).MaximumLength(1000).When(x => !string.IsNullOrWhiteSpace(x.DescriptionEn));
        RuleFor(x => x.DescriptionAr).MaximumLength(1000).When(x => !string.IsNullOrWhiteSpace(x.DescriptionAr));
        RuleFor(x => x.CityArea).NotEmpty().MinimumLength(2).MaximumLength(100);
        RuleFor(x => x.AddressLine).NotEmpty().MinimumLength(4).MaximumLength(300);
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180);
        RuleFor(x => x.Phone).MaximumLength(30).When(x => !string.IsNullOrWhiteSpace(x.Phone));
    }
}

public sealed class UpsertOfferRequestValidator : AbstractValidator<UpsertOfferRequest>
{
    public UpsertOfferRequestValidator()
    {
        RuleFor(x => x.RestaurantId).NotEmpty();
        RuleFor(x => x.TitleEn).NotEmpty().MinimumLength(2).MaximumLength(150);
        RuleFor(x => x.TitleAr).NotEmpty().MinimumLength(2).MaximumLength(150);
        RuleFor(x => x.DiscountLabel).MaximumLength(50).When(x => !string.IsNullOrWhiteSpace(x.DiscountLabel));
        RuleFor(x => x.EndsAtUtc)
            .GreaterThan(x => x.StartsAtUtc)
            .WithMessage("Offer end date must be after start date.");
    }
}
