using UnityEditor;
using UnityEngine;

/// <summary>
/// Entrada independente: so depende da API do Editor e por isso o menu nao
/// desaparece caso outro instalador da Etapa 38 use referencias quebradas.
/// </summary>
public static class SausageRun38C_MenuDireto
{
    [MenuItem("Sausage Run/38 - Casinha do Scooby (instalador corrigido)", false, 38)]
    public static void AbrirMenuPrincipal()
    {
        SausageRun38C_Instalador.Abrir();
    }

    [MenuItem("Tools/Sausage Run/38 - Casinha do Scooby (abrir instalador)", false, 38)]
    public static void AbrirMenuAlternativo()
    {
        SausageRun38C_Instalador.Abrir();
    }

    // Segunda entrada no grupo padrao: fica junto das etapas 37 e 4 quando
    // a lista e ordenada alfabeticamente, sem depender de rolar ate o topo.
    [MenuItem("Sausage Run/38C - Abrir instalador na lista alfabetica", false, 1000)]
    public static void AbrirNaListaAlfabetica()
    {
        SausageRun38C_Instalador.Abrir();
    }

    [MenuItem("Sausage Run/38 - Diagnostico de instalacao", false, 39)]
    public static void AbrirDiagnostico()
    {
        SausageRun38C_Instalador.Abrir(true);
    }

    [InitializeOnLoadMethod]
    private static void AvisarDisponibilidade()
    {
        Debug.Log("[Etapa 38C] Menu registrado: Sausage Run > 38 - Casinha do Scooby (instalador corrigido). Alternativo: Tools > Sausage Run > 38.");
    }
}
