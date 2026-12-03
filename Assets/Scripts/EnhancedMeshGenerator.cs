using System.Collections.Generic;
using UnityEngine;

public class EnhancedMeshGenerator : MonoBehaviour
{
    [Header("Base Material (GPU Instancing Enabled)")]
    public Material baseMaterial;

    [Header("Optional Custom Meshes")]
    public Mesh powerupMesh;


    [Header("Optional Custom Materials per Type")]
    public Material playerMaterial;
    public Material solidMaterial;
    public Material enemyMaterial;
    public Material powerupMaterial;
    public Material instakillMaterial;
    public Material goalMaterial;
    public Material fireballMaterial;

    [Header("Box Dimensions")]
    public float width = 1f;
    public float height = 1f;
    public float depth = 1f;

    [Header("Player")]
    public float movementSpeed = 7f;
    public float jumpForce = 16.5f;
    public float upwardGravity = 30f;
    public float fallGravity = 14f;
    [Range(0f, 1f)] public float airSpeedMultiplier = 0.5f;

    [Header("Camera")]
    public PlayerCameraFollow cameraFollow;
    public float constantZPosition = 0f;

    [Header("Camera Culling")]
    [Range(-1f, 1f)] public float cullDotThreshold = 0.45f;
    public int CulledBoxCount { get; private set; }
    private readonly List<Matrix4x4> culledBuffer = new List<Matrix4x4>();

    private BoxWorld world;
    private PlayerController player;

    private InstancedBoxRenderer playerRenderer;
    private InstancedBoxRenderer solidRenderer;
    private InstancedBoxRenderer enemyRenderer;
    private InstancedBoxRenderer powerupRenderer;
    private InstancedBoxRenderer instakillRenderer;
    private InstancedBoxRenderer goalRenderer;
    private InstancedBoxRenderer fireballRenderer;

    void Start()
    {
        Mesh mesh = CubeMeshBuilder.Build(width, height, depth);
        Mesh pMesh = powerupMesh != null ? powerupMesh : mesh;

        CollisionManager.Instance.ClearAll();
        SetupCamera();

        playerRenderer = new InstancedBoxRenderer(mesh, ResolveMaterial(playerMaterial, new Color(0.15f, 0.55f, 1f)));
        solidRenderer = new InstancedBoxRenderer(mesh, ResolveMaterial(solidMaterial, new Color(0.25f, 0.72f, 0.35f)));
        enemyRenderer = new InstancedBoxRenderer(mesh, ResolveMaterial(enemyMaterial, new Color(0.9f, 0.2f, 0.2f)));
        powerupRenderer = new InstancedBoxRenderer(mesh, ResolveMaterial(powerupMaterial, new Color(1f, 0.85f, 0.1f)));
        instakillRenderer = new InstancedBoxRenderer(mesh, ResolveMaterial(instakillMaterial, new Color(0.12f, 0.12f, 0.12f)));
        goalRenderer = new InstancedBoxRenderer(mesh, ResolveMaterial(goalMaterial, new Color(0.75f, 0.25f, 0.95f)));
        fireballRenderer = new InstancedBoxRenderer(mesh, ResolveMaterial(fireballMaterial, new Color(1f, 0.45f, 0.05f)));

        world = new BoxWorld(width, height, depth, constantZPosition);

        Vector3 playerStart = new Vector3(0f, 1f, constantZPosition);
        world.CreatePlayer(playerStart);
        world.BuildDefaultLevel();

        player = new PlayerController(
            world,
            cameraFollow,
            playerStart,
            movementSpeed,
            jumpForce,
            upwardGravity,
            fallGravity,
            airSpeedMultiplier);

        GetComponent<GameHUD>()?.Bind(player, this);
    }

    void Update()
    {
        if (player == null || world == null) return;

        if (!player.IsDead && !player.HasWon)
        {
            player.Tick(Time.deltaTime);
            world.TickEntities(Time.deltaTime);
        }

        CulledBoxCount = 0;
        RenderWithCulling(playerRenderer, world.PlayerMatrices);
        RenderWithCulling(solidRenderer, world.SolidMatrices);
        RenderWithCulling(enemyRenderer, world.EnemyMatrices);
        RenderWithCulling(powerupRenderer, world.PowerupMatrices);
        RenderWithCulling(instakillRenderer, world.InstakillMatrices);
        RenderWithCulling(goalRenderer, world.GoalMatrices);
        fireballRenderer.Render(world.FireballMatrices);

    }

    private void RenderWithCulling(InstancedBoxRenderer renderer, List<Matrix4x4> source)
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            renderer.Render(source);
            return;
        }

        Vector3 camPos = cam.transform.position;
        Vector3 camForward = cam.transform.forward;

         culledBuffer.Clear();
        for (int i = 0; i < source.Count; i++)
        {
            Matrix4x4 m = source[i];

            // Check Matrix4x4.zero directly before touching lossyScale (avoids ValidTRS assertion)
            if (m == Matrix4x4.zero)
            {
                culledBuffer.Add(Matrix4x4.zero);
                continue;
            }

            Vector3 boxPos = m.GetPosition();
            Vector3 toBox = (boxPos - camPos).normalized;
            float dot = Vector3.Dot(camForward, toBox);

            if (dot < cullDotThreshold)
            {
                culledBuffer.Add(Matrix4x4.TRS(boxPos, m.rotation, Vector3.zero));
                CulledBoxCount++;
            }
            else
            {
                culledBuffer.Add(m);
            }
        }

        renderer.Render(culledBuffer);
    }

    private Material ResolveMaterial(Material assigned, Color fallbackColor)
    {
        if (assigned != null) return assigned;

        Material mat = new Material(baseMaterial);
        mat.color = fallbackColor;
        mat.enableInstancing = true;
        return mat;
    }

    private void SetupCamera()
    {
        if (cameraFollow != null) return;

        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            cameraFollow = mainCamera.GetComponent<PlayerCameraFollow>();
            if (cameraFollow == null)
            {
                cameraFollow = mainCamera.gameObject.AddComponent<PlayerCameraFollow>();
            }
        }
        else
        {
            GameObject cameraObj = new GameObject("PlayerCamera");
            Camera cam = cameraObj.AddComponent<Camera>();
            cameraFollow = cameraObj.AddComponent<PlayerCameraFollow>();
            cam.tag = "MainCamera";
        }

        cameraFollow.offset = new Vector3(0f, 1.5f, -15f);
        cameraFollow.smoothSpeed = 0.12f;
    }
}