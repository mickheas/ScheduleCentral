namespace ScheduleCentral.Models
{
    public interface ITenantScoped
    {
        int InstitutionId { get; set; }
    }
}
