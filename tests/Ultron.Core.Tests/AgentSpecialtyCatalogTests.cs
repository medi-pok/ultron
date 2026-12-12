using Ultron.Core.Agents;
using Ultron.Core.Execution;
using Xunit;

namespace Ultron.Core.Tests;

public sealed class AgentSpecialtyCatalogTests
{
    [Fact]
    public void EveryRegisteredRoleHasOneDistinctSpecialty()
    {
        var roles = Enum.GetValues<AgentRole>();
        var specialties = AgentSpecialtyCatalog.All;

        Assert.Equal(roles.Length, specialties.Count);
        Assert.Equal(roles.Order(), specialties.Select(item => item.Role).Order());
        Assert.Equal(specialties.Count,
            specialties.Select(item => item.DisplayName).Distinct(StringComparer.Ordinal).Count());
        Assert.All(specialties, item =>
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Department));
            Assert.NotEmpty(item.Skills);
            Assert.False(string.IsNullOrWhiteSpace(item.SystemInstructions));
        });
    }

    [Theory]
    [InlineData(AgentRole.Director, "planning")]
    [InlineData(AgentRole.Researcher, "technical research")]
    [InlineData(AgentRole.Engineer, "C#")]
    [InlineData(AgentRole.Analyst, "data analysis")]
    [InlineData(AgentRole.Inspector, "security review")]
    [InlineData(AgentRole.Archivist, "documentation")]
    public void SpecialtyCatalogExposesRoleSpecificSkills(AgentRole role, string expectedSkill)
    {
        Assert.Contains(expectedSkill, AgentSpecialtyCatalog.Get(role).Skills);
    }
}
