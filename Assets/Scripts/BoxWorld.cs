using System.Collections.Generic;
using UnityEditor.ShaderKeywordFilter;
using UnityEngine;

public enum BoxCategory
{
    Player,
    Solid,
    Enemy,
    Powerup,
    Instakill,
    Goal,
    Fireball
}

public enum PowerupType
{
    None,
    Fireball,
    ExtraLife,
    Invincibility
}

public class BoxEntity
{
    public int Id;
    public BoxCategory Category;
    public PowerupType Powerup;
    public int BatchIndex;
    public Vector3 Position;
    public Vector3 Scale;
    public bool Active = true;
    public GameObject VisualObject;
    
    // For patrolling enemies or moving fireballs
    public float MinX;
    public float MaxX;
    public float Speed;
    public int Direction = 1;
}

// Holds every box in the world grouped by render batch (color) and keeps
// each box's render matrix and CollisionManager entry in sync.
public class BoxWorld
{
    public List<Matrix4x4> PlayerMatrices { get; } = new List<Matrix4x4>();
    public List<Matrix4x4> SolidMatrices { get; } = new List<Matrix4x4>();
    public List<Matrix4x4> EnemyMatrices { get; } = new List<Matrix4x4>();
    public List<Matrix4x4> PowerupMatrices { get; } = new List<Matrix4x4>();
    public List<Matrix4x4> InstakillMatrices { get; } = new List<Matrix4x4>();
    public List<Matrix4x4> GoalMatrices { get; } = new List<Matrix4x4>();
    public List<Matrix4x4> FireballMatrices { get; } = new List<Matrix4x4>();

    public Dictionary<int, BoxEntity> Entities { get; } = new Dictionary<int, BoxEntity>();
    public List<BoxEntity> Enemies { get; } = new List<BoxEntity>();
    public List<BoxEntity> Fireballs { get; } = new List<BoxEntity>();

    public int PlayerId { get; private set; } = -1;

    private readonly float width;
    private readonly float height;
    private readonly float depth;
    private readonly float zPos;

    public BoxWorld(float width, float height, float depth, float zPos = 0f)
    {
        this.width = width;
        this.height = height;
        this.depth = depth;
        this.zPos = zPos;
    }

    public void CreatePlayer(Vector3 position)
    {
        BoxEntity entity = CreateEntity(BoxCategory.Player, position, Vector3.one, PowerupType.None, isPlayer: true);
        PlayerId = entity.Id;
    }

    public void AddSolid(Vector3 position, Vector3 scale)
    {
        CreateEntity(BoxCategory.Solid, position, scale, PowerupType.None);
    }

    public void AddEnemy(Vector3 startPos, float patrolDistance, float speed = 3f)
    {
        BoxEntity enemy = CreateEntity(BoxCategory.Enemy, startPos, new Vector3(1f, 1f, 1f), PowerupType.None);
        enemy.MinX = startPos.x - patrolDistance;
        enemy.MaxX = startPos.x + patrolDistance;
        enemy.Speed = speed;
        Enemies.Add(enemy);
    }

    public void AddPowerup(Vector3 position, PowerupType type)
    {
        CreateEntity(BoxCategory.Powerup, position, new Vector3(0.8f, 0.8f, 0.8f), type);
    }

    public void AddInstakill(Vector3 position, Vector3 scale)
    {
        CreateEntity(BoxCategory.Instakill, position, scale, PowerupType.None);
    }

    public void AddGoal(Vector3 position, Vector3 scale)
    {
        CreateEntity(BoxCategory.Goal, position, scale, PowerupType.None);
    }

    public BoxEntity SpawnFireball(Vector3 position, int direction, float speed = 14f)
    {
        Vector3 spawnPos = new Vector3(position.x, position.y, position.z);
        BoxEntity fb = CreateEntity(BoxCategory.Fireball, position, new Vector3(0.45f, 0.45f, 0.45f), PowerupType.None);
        fb.Direction = direction >= 0 ? 1 : -1;
        fb.Speed = speed;
        Fireballs.Add(fb);
        return fb;
    }

    public void MovePlayer(Vector3 position)
    {
        if (!Entities.TryGetValue(PlayerId, out BoxEntity player)) return;
        UpdateEntityPosition(player, position);
    }

    public void UpdateEntityPosition(BoxEntity entity, Vector3 newPosition)
    {
        if (!entity.Active) return;

        entity.Position = newPosition;
        Vector3 visualCorner = newPosition - ScaledSize(entity.Scale) * 0.5f;
        Matrix4x4 matrix = Matrix4x4.TRS(visualCorner, Quaternion.identity, entity.Scale);
        GetBatchList(entity.Category)[entity.BatchIndex] = matrix;

        CollisionManager.Instance.UpdateCollider(entity.Id, newPosition, ScaledSize(entity.Scale));
        CollisionManager.Instance.UpdateMatrix(entity.Id, matrix);

    }

    public void DeactivateEntity(BoxEntity entity)
    {
        if (entity == null || !entity.Active) return;

        entity.Active = false;
        GetBatchList(entity.Category)[entity.BatchIndex] = Matrix4x4.zero;
        CollisionManager.Instance.RemoveCollider(entity.Id);
    }

    public void TickEntities (float deltaTime)
    {
        for (int i = 0; i < Enemies.Count; i++)
        {
            BoxEntity enemy = Enemies[i];
            if (!enemy.Active) continue;

            Vector3 nextPos = enemy.Position + new Vector3(enemy.Direction * enemy.Speed * deltaTime, 0f, 0f);
            if (nextPos.x >= enemy.MaxX)
            {
                nextPos.x = enemy.MaxX;
                enemy.Direction = -1;
            }
            else if (nextPos.x <= enemy.MinX)
            {
                nextPos.x = enemy.MinX;
                enemy.Direction = 1;
            }

            UpdateEntityPosition(enemy, nextPos);
        }

        // 2. Update active fireballs
        for (int i = Fireballs.Count - 1; i >= 0; i--)
        {
            BoxEntity fb = Fireballs[i];
            if (!fb.Active)
            {
                Fireballs.RemoveAt(i);
                continue;
            }

            Vector3 nextPos = new Vector3(
                fb.Position.x + fb.Direction * fb.Speed * deltaTime,
                fb.Position.y,
                fb.Position.z);

            if (CollisionManager.Instance.CheckCollision(fb.Id, nextPos, out List<int> hitIds))
            {
                bool hitSomething = false;
                foreach (int id in hitIds)
                {
                    if (!Entities.TryGetValue(id, out BoxEntity hit) || !hit.Active) continue;
                    if (hit.Category == BoxCategory.Player || hit.Category == BoxCategory.Powerup || hit.Category == BoxCategory.Fireball) continue;

                    if (hit.Category == BoxCategory.Enemy)
                    {
                        DeactivateEntity(hit);
                    }

                    hitSomething = true;
                }

                if (hitSomething)
                {
                    DeactivateEntity(fb);
                    Fireballs.RemoveAt(i);
                    continue;
                }
            }

            UpdateEntityPosition(fb, nextPos);

            if (Mathf.Abs(nextPos.x) > 120f)
            {
                DeactivateEntity(fb);
                Fireballs.RemoveAt(i);
            }
        }
    }

    public void BuildDefaultLevel()
    {
        // --- Ground & Gaps ---
        AddSolid(new Vector3(5f, -2f, zPos), new Vector3(24f, 1f, 2f));    // Start ground (-7 to 17)
        AddSolid(new Vector3(30.5f, -2f, zPos), new Vector3(21f, 1f, 2f));   // Mid ground (21 to 41)
        AddSolid(new Vector3(57.2f, -2f, zPos), new Vector3(26f, 1f, 2f));   // Final ground (46 to 72)

        // --- Elevated Platforms ---
        AddSolid(new Vector3(8f, 1.2f, zPos), new Vector3(4f, 0.6f, 1f));
        AddSolid(new Vector3(15f, 3.2f, zPos), new Vector3(4f, 0.6f, 1f));
        AddSolid(new Vector3(27f, 1.5f, zPos), new Vector3(5f, 0.6f, 1f));
        AddSolid(new Vector3(35f, 3.8f, zPos), new Vector3(4f, 0.6f, 1f));
        AddSolid(new Vector3(52f, 1.8f, zPos), new Vector3(5f, 0.6f, 1f));
        AddSolid(new Vector3(60f, 4.0f, zPos), new Vector3(4f, 0.6f, 1f));

        // --- Powerups (All 3 types represented) ---
        AddPowerup(new Vector3(8f, 2.3f, zPos), PowerupType.Fireball);
        AddPowerup(new Vector3(15f, 4.3f, zPos), PowerupType.ExtraLife);
        AddPowerup(new Vector3(35f, 4.9f, zPos), PowerupType.Invincibility);
        AddPowerup(new Vector3(60f, 5.1f, zPos), PowerupType.Fireball);

        // --- Patrolling Enemies ---
        AddEnemy(new Vector3(11f, -1.0f, zPos), patrolDistance: 3.5f, speed: 2.5f);
        AddEnemy(new Vector3(29f, -1.0f, zPos), patrolDistance: 4.5f, speed: 3.2f);
        AddEnemy(new Vector3(54f, -1.0f, zPos), patrolDistance: 4.0f, speed: 3.8f);

        // --- Instakill Obstacles (Spikes / Lava Blocks) ---
        AddInstakill(new Vector3(18.5f, -2.0f, zPos), new Vector3(2.8f, 0.9f, 2f));  // Pit 1
        AddInstakill(new Vector3(42.6f, -2.0f, zPos), new Vector3(3.0f, 0.9f, 2f)); // Pit 2
        AddInstakill(new Vector3(49f, -1.1f, zPos), new Vector3(1.2f, 0.8f, 1.5f)); // Surface spike

        // --- End Goal ---
        AddGoal(new Vector3(69f, 0.5f, zPos), new Vector3(1.5f, 4f, 1.5f));
    }

    private BoxEntity CreateEntity(BoxCategory category, Vector3 position, Vector3 scale, PowerupType powerup, bool isPlayer = false)
    {
        Vector3 colliderSize = ScaledSize(scale);
        int id = CollisionManager.Instance.RegisterCollider(position, colliderSize, isPlayer);

        List<Matrix4x4> batchList = GetBatchList(category);
        Vector3 visualCorner = position - colliderSize * 0.5f;
        Matrix4x4 matrix = Matrix4x4.TRS(visualCorner, Quaternion.identity, scale);
        int batchIndex = batchList.Count;
        batchList.Add(matrix);

        CollisionManager.Instance.UpdateMatrix(id, matrix);

        BoxEntity entity = new BoxEntity
        {
            Id = id,
            Category = category,
            Powerup = powerup,
            BatchIndex = batchIndex,
            Position = position,
            Scale = scale,
            Active = true
        };

        Entities[id] = entity;
        return entity;
    }

    private List<Matrix4x4> GetBatchList(BoxCategory category)
    {
        switch (category)
        {
            case BoxCategory.Player: return PlayerMatrices;
            case BoxCategory.Solid: return SolidMatrices;
            case BoxCategory.Enemy: return EnemyMatrices;
            case BoxCategory.Powerup: return PowerupMatrices;
            case BoxCategory.Instakill: return InstakillMatrices;
            case BoxCategory.Goal: return GoalMatrices;
            case BoxCategory.Fireball: return FireballMatrices;
            default: return SolidMatrices;
        }
    }

    private Vector3 ScaledSize(Vector3 scale) => new Vector3(width * scale.x, height * scale.y, depth * scale.z);
}
