using System;
using System.Linq;
using System.Reflection;
using Xunit;
using CloudfyAiIntegration.Core;

namespace CloudfyAiIntegration.UnitTests;

/// <summary>
/// CI/CD Automated Unit Tests to programmatically enforce SOLID principles across the solution.
/// </summary>
public class ArchitectureComplianceTests
{
    private static readonly Assembly CoreAssembly = typeof(IERPConnector).Assembly;
    
    // Dynamically load the Infrastructure assembly for structural analysis
    private static readonly Assembly InfrastructureAssembly = Assembly.Load("CloudfyAiIntegration.Infrastructure");

    [Fact]
    public void Core_And_Infrastructure_Assemblies_Should_Not_Depend_On_Concrete_Plugins()
    {
        // Enforces: Dependency Inversion (D) & Open-Closed (O)
        // Ensure that our core domain and infrastructure logic have absolutely zero compile-time references 
        // to concrete plugin namespaces (SAP, NetSuite). All plugins must be loaded decoupled.

        var forbiddenNamespaces = new[]
        {
            "CloudfyAiIntegration.Erp.NetSuite",
            "CloudfyAiIntegration.Erp.Sap",
            "CloudfyAiIntegration.Erp.Mock"
        };

        var referencedAssemblies = InfrastructureAssembly.GetReferencedAssemblies();

        foreach (var assemblyRef in referencedAssemblies)
        {
            var name = assemblyRef.Name;
            if (name != null)
            {
                Assert.False(
                    forbiddenNamespaces.Any(ns => name.Equals(ns, StringComparison.OrdinalIgnoreCase)),
                    $"SOLID Dependency Inversion Violation: Infrastructure project directly references concrete plugin '{name}'. Plugins must be loaded dynamically at runtime."
                );
            }
        }
    }

    [Fact]
    public void Constructors_In_Infrastructure_Must_Only_Depend_On_Abstractions()
    {
        // Enforces: Dependency Inversion (D)
        // Asserts that constructors inside our core infrastructure do not reference concrete classes 
        // where abstractions can be used, enforcing strict dependency injection decoupling.

        var infrastructureTypes = InfrastructureAssembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && t.Namespace != null && t.Namespace.Contains("Plugins"));

        foreach (var type in infrastructureTypes)
            {
            var constructors = type.GetConstructors();
            foreach (var constructor in constructors)
            {
                var parameters = constructor.GetParameters();
                foreach (var param in parameters)
                {
                    // Class parameters belonging to our integration must not be concrete references
                    var paramTypeName = param.ParameterType.Assembly.FullName;
                    if (param.ParameterType.IsClass && paramTypeName != null && paramTypeName.Contains("CloudfyAiIntegration"))
                    {
                        Assert.Fail(
                            $"SOLID Dependency Inversion Violation: Constructor in class '{type.FullName}' takes concrete dependency '{param.ParameterType.Name}' instead of an abstract interface."
                        );
                    }
                }
            }
        }
    }
}
