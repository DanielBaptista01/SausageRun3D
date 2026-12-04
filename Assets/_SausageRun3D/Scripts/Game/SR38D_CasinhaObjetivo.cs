using System;
using System.Reflection;
using UnityEngine;

// Classe isolada: nao substitui os scripts existentes de Scooby, Maria,
// bolinha ou GameManager. A casinha acompanha seu proprio Transform.
[DefaultExecutionOrder(-1200)]
public sealed class SR38D_CasinhaObjetivo : MonoBehaviour
{
    [Header("Casinha e spawn")]
    public Transform pontoSpawn;
    public Transform scooby;
    public bool usarComoSpawn = true;

    [Header("Area interior em coordenadas locais")]
    public Vector3 centroLocal = new Vector3(0f, 0.37f, 0.04f);
    public Vector3 dimensoesLocais = new Vector3(1.06f, 0.73f, 1.20f);

    private MonoBehaviour gerenciador;
    private MonoBehaviour bolinha;
    private MonoBehaviour desafio;
    private PropertyInfo propCarregada;
    private PropertyInfo propLiberada;
    private PropertyInfo propVenceu;
    private MethodInfo metodoVitoria;
    private bool concluiu;

    private void Awake()
    {
        ResolverReferencias();
        if (usarComoSpawn && scooby != null && pontoSpawn != null)
        {
            CharacterController cc = scooby.GetComponent<CharacterController>();
            bool antes = cc != null && cc.enabled;
            if (antes) cc.enabled = false;
            scooby.SetPositionAndRotation(pontoSpawn.position, pontoSpawn.rotation);
            Physics.SyncTransforms();
            if (antes) cc.enabled = true;
        }
    }

    private void Start() { ResolverReferencias(); }

    private void ResolverReferencias()
    {
        if (scooby == null)
        {
            GameObject go = GameObject.Find("Scooby");
            if (go != null) scooby = go.transform;
        }
        if (pontoSpawn == null) pontoSpawn = transform.Find("Spawn_Scooby");

        MonoBehaviour[] todos = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (MonoBehaviour componente in todos)
        {
            if (componente == null) continue;
            string nome = componente.GetType().Name;
            if (nome == "SausageRunGameManager") gerenciador = componente;
            else if (nome == "BolinhaColetavel") bolinha = componente;
            else if (nome == "DesafioBiscoitos") desafio = componente;
        }

        if (gerenciador != null)
        {
            Type t = gerenciador.GetType();
            metodoVitoria = t.GetMethod("ConcluirPartida", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            propVenceu = t.GetProperty("Venceu", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        }
        if (bolinha != null)
            propCarregada = bolinha.GetType().GetProperty("Carregada", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (desafio != null)
            propLiberada = desafio.GetType().GetProperty("BolinhaLiberada", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    }

    private bool LeBool(MonoBehaviour alvo, PropertyInfo prop)
    {
        if (alvo == null || prop == null || prop.PropertyType != typeof(bool)) return false;
        try { return (bool)prop.GetValue(alvo, null); }
        catch (Exception) { return false; }
    }

    private void Update()
    {
        if (concluiu || scooby == null) return;
        if (!EstaDentro(scooby.position + Vector3.up * 0.25f)) return;
        if (gerenciador == null || bolinha == null || metodoVitoria == null || propCarregada == null)
        {
            ResolverReferencias();
            if (gerenciador == null || bolinha == null || metodoVitoria == null || propCarregada == null)
                return;
        }
        if (!LeBool(bolinha, propCarregada)) return;
        if (desafio != null && propLiberada != null && !LeBool(desafio, propLiberada)) return;
        if (propVenceu != null && LeBool(gerenciador, propVenceu)) { concluiu = true; return; }

        try
        {
            metodoVitoria.Invoke(gerenciador, null);
            concluiu = true;
            Debug.Log("[38D] Scooby levou a bolinha para dentro da casinha. Vitoria!");
        }
        catch (Exception ex)
        {
            Debug.LogError("[38D] Nao foi possivel acionar a vitoria da casinha: " + ex.Message);
        }
    }

    public bool EstaDentro(Vector3 pontoMundo)
    {
        Vector3 local = transform.InverseTransformPoint(pontoMundo) - centroLocal;
        Vector3 metade = dimensoesLocais * 0.5f;
        return Mathf.Abs(local.x) <= metade.x &&
               Mathf.Abs(local.y) <= metade.y &&
               Mathf.Abs(local.z) <= metade.z;
    }

    private void OnDrawGizmosSelected()
    {
        Matrix4x4 antiga = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.12f, 0.78f, 0.30f, 0.25f);
        Gizmos.DrawCube(centroLocal, dimensoesLocais);
        Gizmos.color = new Color(0.10f, 0.65f, 0.23f, 1f);
        Gizmos.DrawWireCube(centroLocal, dimensoesLocais);
        Gizmos.matrix = antiga;
    }
}
