using System;
using UnityEngine;

/// <summary>Use in disposable release copies to match the resource folder's export options.</summary>
public static class AdsCallerDeploymentExport
{
    public static void Run()
    {
        AdsCallerPackageExporter.ExportForValidation(
            Environment.GetEnvironmentVariable("ADSCALLER_DEPLOY_COMPOSITION"),
            Environment.GetEnvironmentVariable("ADSCALLER_DEPLOY_OUTPUT"), true, true);
        Debug.Log("ADSCALLER_DEPLOY_EXPORT_PASS");
    }
}
