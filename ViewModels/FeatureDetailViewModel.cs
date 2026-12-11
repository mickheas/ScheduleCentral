namespace ScheduleCentral.Models.ViewModels
{
    public class FeatureHighlightItem
    {
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string Icon { get; set; } = "bi-check-circle-fill";
    }

    public class FeatureLinkSummary
    {
        public string Slug { get; set; } = "";
        public string Title { get; set; } = "";
        public string ShortSummary { get; set; } = "";
        public string Icon { get; set; } = "";
        public string AccentClass { get; set; } = "text-primary";
    }

    public class FeatureDetailViewModel
    {
        public string Slug { get; set; } = "";
        public string BadgeText { get; set; } = "";
        public string Title { get; set; } = "";
        public string Subtitle { get; set; } = "";
        public string Overview { get; set; } = "";
        public string Icon { get; set; } = "";
        public string AccentGradient { get; set; } = "linear-gradient(180deg, #cbdbe9 0%, #3b6f9c 100%)";

        public string? PrimaryCtaLabel { get; set; }
        public string? PrimaryCtaUrl { get; set; }
        public string? DemoRole { get; set; }
        public string? DemoRoleLabel { get; set; }

        public List<FeatureHighlightItem> Highlights { get; set; } = new();
        public List<string> WorkflowSteps { get; set; } = new();
        public List<FeatureLinkSummary> OtherFeatures { get; set; } = new();
    }
}

