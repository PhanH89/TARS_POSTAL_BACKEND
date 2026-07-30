using Microsoft.EntityFrameworkCore;
using TARS_BACKEND.Data;
using TARS_BACKEND.DTOs;
using TARS_BACKEND.Models;

namespace TARS_BACKEND.Services;

public interface IReferenceDataService
{
    Task<IReadOnlyList<BranchDto>> GetBranchesAsync();
    Task<BranchDto> CreateBranchAsync(CreateBranchDto request);
    Task<IReadOnlyList<PricingRuleDto>> GetPricingRulesAsync();
    Task<PricingRuleDto> UpsertPricingRuleAsync(UpsertPricingRuleDto request);
}

public class ReferenceDataService : IReferenceDataService
{
    private readonly ApplicationDbContext _db;

    public ReferenceDataService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<BranchDto>> GetBranchesAsync()
    {
        return await _db.Branches.AsNoTracking().OrderBy(b => b.Id).Select(b => ToDto(b)).ToListAsync();
    }

    public async Task<BranchDto> CreateBranchAsync(CreateBranchDto request)
    {
        var branch = new Branch
        {
            Id = request.Id.Trim().ToUpperInvariant(),
            BranchName = request.BranchName.Trim(),
            PhoneNumber = request.PhoneNumber.Trim(),
            Province = request.Province.Trim(),
            Address = request.Address.Trim(),
            Pincode = request.Pincode.Trim()
        };
        _db.Branches.Add(branch);
        await _db.SaveChangesAsync();
        return ToDto(branch);
    }

    public async Task<IReadOnlyList<PricingRuleDto>> GetPricingRulesAsync()
    {
        return await _db.PricingRules.AsNoTracking()
            .OrderBy(p => p.FromProvince)
            .ThenBy(p => p.ToProvince)
            .Select(p => ToDto(p))
            .ToListAsync();
    }

    public async Task<PricingRuleDto> UpsertPricingRuleAsync(UpsertPricingRuleDto request)
    {
        var senderProvince = request.FromProvince.Trim();
        var receiverProvince = request.ToProvince.Trim();
        var rule = await _db.PricingRules.SingleOrDefaultAsync(p => p.FromProvince == senderProvince && p.ToProvince == receiverProvince);
        if (rule is null)
        {
            rule = new PricingRule { FromProvince = senderProvince, ToProvince = receiverProvince };
            _db.PricingRules.Add(rule);
        }

        rule.BasePrice = request.BasePrice;
        rule.BaseWeight = request.BaseWeight;
        rule.PricePerKg = request.PricePerKg;
        rule.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return ToDto(rule);
    }

    private static BranchDto ToDto(Branch branch)
    {
        return new BranchDto(branch.Id, branch.BranchName, branch.PhoneNumber, branch.Province, branch.Address, branch.Pincode);
    }

    private static PricingRuleDto ToDto(PricingRule rule)
    {
        return new PricingRuleDto(rule.Id, rule.FromProvince, rule.ToProvince, rule.BasePrice, rule.BaseWeight, rule.PricePerKg, rule.UpdatedAt);
    }
}
