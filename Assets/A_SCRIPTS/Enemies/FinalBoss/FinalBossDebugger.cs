using UnityEngine;

// Panel de botones para probar el Final Boss en Play: cada ataque por separado, los combos,
// cambiar de fase, la intro, la muerte, sacarle vida y matarlo.
// Se muestra/oculta con F1. Solo funciona en el editor y en Development Builds (no aparece en el build final).
// Agregalo al mismo objeto que el FinalBossController.
public class FinalBossDebugger : MonoBehaviour
{
    // los campos van afuera del #if para que el layout de serialización sea igual en todos los builds
    [SerializeField] private FinalBossController _controller;
    [SerializeField] private KeyCode _toggleKey = KeyCode.F1;
    [SerializeField] private bool _visible = true;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private Vector2 _scroll;
    private GUIStyle _title;

    private void Awake()
    {
        if (_controller == null) _controller = GetComponent<FinalBossController>();
    }

    private void Update()
    {
        if (Input.GetKeyDown(_toggleKey)) _visible = !_visible;
    }

    private void OnGUI()
    {
        if (!_visible || _controller == null) return;
        if (_title == null) _title = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };

        GUILayout.BeginArea(new Rect(10, 10, 230, Screen.height - 20), GUI.skin.box);
        _scroll = GUILayout.BeginScrollView(_scroll);

        GUILayout.Label($"FINAL BOSS — Fase {_controller.Fase}   (F1 oculta)", _title);

        bool paused = GUILayout.Toggle(_controller.LoopPaused, " Pausar loop de ataques");
        if (paused != _controller.LoopPaused) _controller.Debug_SetLoopPaused(paused);

        GUILayout.Space(6);
        GUILayout.Label("Cinemáticas", _title);
        if (GUILayout.Button("Intro")) _controller.Debug_Intro();
        if (GUILayout.Button("Muerte (preview, vuelve)")) _controller.Debug_DeathPreview();

        GUILayout.Space(6);
        GUILayout.Label("Fases", _title);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Fase 1")) _controller.Debug_SetFase(1);
        if (GUILayout.Button("Fase 2")) _controller.Debug_SetFase(2);
        if (GUILayout.Button("Fase 3")) _controller.Debug_SetFase(3);
        GUILayout.EndHorizontal();

        GUILayout.Space(6);
        GUILayout.Label("Vida", _title);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("-10%")) _controller.Debug_Damage(0.1f);
        if (GUILayout.Button("-25%")) _controller.Debug_Damage(0.25f);
        if (GUILayout.Button("Matar")) _controller.Debug_Kill();
        GUILayout.EndHorizontal();

        GUILayout.Space(6);
        GUILayout.Label("Ataques", _title);
        Attack("Arpón", FinalBossController.BossAttack.Harpoon);
        Attack("Cañones de veneno", FinalBossController.BossAttack.PoisonCannons);
        Attack("Dash (+ encallado)", FinalBossController.BossAttack.Dash);
        Attack("Tentáculos", FinalBossController.BossAttack.Tentacles);
        Attack("Tentáculo gigante (barrido)", FinalBossController.BossAttack.TentacleSweep);
        Attack("Remolino", FinalBossController.BossAttack.Whirlpool);
        Attack("Flota fantasma (andanada)", FinalBossController.BossAttack.GhostBroadside);
        Attack("Bombardeo", FinalBossController.BossAttack.Bombardment);
        Attack("Hundirse y emerger", FinalBossController.BossAttack.Submerge);
        Attack("Órbita (veneno)", FinalBossController.BossAttack.Orbit);
        Attack("Cerco de enemigos", FinalBossController.BossAttack.Cerco);
        Attack("Línea de fuego", FinalBossController.BossAttack.LineaFuego);
        Attack("DashEnemies", FinalBossController.BossAttack.DashEnemies);

        GUILayout.Space(6);
        GUILayout.Label("Combos", _title);
        Attack("Arpón → Dash", FinalBossController.BossAttack.HarpoonThenDash);
        Attack("Tentáculos + Cerco", FinalBossController.BossAttack.TentaclesAndCerco);
        Attack("Tentáculos + Cañones", FinalBossController.BossAttack.TentaclesAndCannons);
        Attack("Remolino + Bombardeo", FinalBossController.BossAttack.WhirlpoolAndBombardment);
        Attack("Barrido + Tentáculos", FinalBossController.BossAttack.SweepAndTentacles);
        Attack("Flota + Cañones", FinalBossController.BossAttack.GhostBroadsideAndCannons);

        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    private void Attack(string label, FinalBossController.BossAttack attack)
    {
        if (GUILayout.Button(label)) _controller.Debug_Attack(attack);
    }
#endif
}
