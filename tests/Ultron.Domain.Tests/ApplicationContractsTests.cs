using System;
using Ultron.Application.Ports;
using Xunit;

namespace Ultron.Domain.Tests
{
    public sealed class ApplicationContractsTests
    {
        [Fact]
        public void AuthorizationCanRepresentExplicitDenial()
        {
            var decision = ToolAuthorizationDecision.Deny("No matching capability grant.");

            Assert.False(decision.IsAllowed);
            Assert.False(decision.RequiresHumanApproval);
            Assert.Contains("capability", decision.Reason);
        }

        [Fact]
        public void SuccessfulExecutionRequiresAResultSummary()
        {
            Assert.Throws<ArgumentException>(() =>
                new WorkItemExecutionResult(true, "  "));
        }

        [Fact]
        public void AuthorizedToolInvocationCannotBeConstructedOutsideApplicationAssembly()
        {
            var constructors = typeof(AuthorizedToolInvocation).GetConstructors(
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public);

            Assert.Empty(constructors);
        }

        [Fact]
        public void InferenceInputRejectsUnboundedTokenRequests()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new InferenceInput("researcher", "system", "user", 8193));
        }
    }
}
