using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class PresentationBuild
{
    [MenuItem("Tools/Generar version para presentar")]
    public static void Run()
    {
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes=new[]{"Assets/0_0Scenes/LaUltimaRonda.unity"},
            locationPathName="Builds/Presentacion/LaUltimaRonda.exe",
            target=BuildTarget.StandaloneWindows64,
            options=BuildOptions.None
        });
        Debug.Log("PRESENTATION_BUILD "+report.summary.result);
        if(Application.isBatchMode)EditorApplication.Exit(report.summary.result==BuildResult.Succeeded?0:1);
        else EditorUtility.DisplayDialog("Versión para presentar",
            report.summary.result==BuildResult.Succeeded
                ? "Ejecutable generado en Builds/Presentacion/LaUltimaRonda.exe."
                : "No se pudo generar el ejecutable. Revisa la consola.","Aceptar");
    }
}
