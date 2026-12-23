// SPDX-License-Identifier: MIT
using UnityEngine;

/// <summary>
/// The testbed's 2D game (<c>-astraScene flat</c>, or <c>flat-deep</c> with a perspective camera far off, as many
/// 2D games have): sprites on sorting layers' orders, a player with a <see cref="Rigidbody2D"/>, tagged
/// <c>Player</c>, that runs right, jumps a gap and onto a platform, comes back, jumps on the spot, stands, and
/// goes through a door into another room. Pillars of the foreground must hide her, the wall behind must not; she
/// must jump where the player did and stand only on the ground. <c>flat-nested</c>: the player and the level hang
/// under one object. <c>flat-two</c>: the player is a box with a circle below it for the feet. She must behave the
/// same in all of them.
/// </summary>
sealed class FlatScene
{
    const float Speed = 5, Leap = 11;
    /// <summary>Where the player goes, one after the other: x to reach, or a wait in seconds.</summary>
    static readonly (float x, float wait, bool door)[] Plan =
    {
        (24, 0, false), (24, 3, false), (2, 0, false), (2, 4, false), (62, 0, true), (74, 0, false), (74, 60, false),
    };
    /// <summary>Jumps on the way: passing this x to the right, or to the left.</summary>
    static readonly float[] Right = { 5.4f, 12.6f }, Left = { 9.8f };

    readonly Camera cam;
    readonly Rigidbody2D body;
    int step;
    float waited, lastX, hop;

    public Vector3 Position => body.transform.position;

    public FlatScene(Camera camera, string kind)
    {
        bool deep = kind == "flat-deep";
        level = kind == "flat-nested" ? new GameObject("Level").transform : null;
        cam = camera;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.16f, 0.2f, 0.3f);
        cam.orthographic = !deep;
        cam.orthographicSize = 5;
        cam.fieldOfView = 15;
        cam.transform.rotation = Quaternion.identity;
        // Behind everything, then the ground, the player (order 0), the foreground.
        Sprite("Back wall", 30, 3, 120, 10, new Color(0.27f, 0.33f, 0.45f), -20, false);
        for (int i = 0; i < 24; i++) Sprite("Brick", -10 + i * 4, 2 + i % 3, 1.4f, 0.7f, new Color(0.33f, 0.4f, 0.53f), -10, false);
        var earth = new Color(0.35f, 0.5f, 0.3f);
        Sprite("Ground", -3, -1, 18, 2, earth, -5, true);
        Sprite("Ground", 18, -1, 18, 2, earth, -5, true);
        Sprite("Platform", 17, 2.2f, 4, 0.5f, new Color(0.6f, 0.45f, 0.25f), -5, true);
        Sprite("Other room", 68, -1, 20, 2, new Color(0.5f, 0.35f, 0.45f), -5, true);
        Sprite("Pillar", 3, 1.5f, 0.6f, 5, new Color(0.08f, 0.08f, 0.1f), 10, false);
        Sprite("Pillar", 21.5f, 1.5f, 0.6f, 5, new Color(0.08f, 0.08f, 0.1f), 10, false);

        var player = Sprite("Player", -4, 0.8f, 0.8f, 1.6f, new Color(0.25f, 0.55f, 1f), 0, true);
        player.tag = "Player";
        body = player.AddComponent<Rigidbody2D>();
        body.gravityScale = 2;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        var smooth = new PhysicsMaterial2D { friction = 0 };
        var box = player.GetComponent<BoxCollider2D>();
        box.sharedMaterial = smooth;
        if (kind == "flat-two")
        {
            // The box ends 0.64 above the ground, the circle (0.4 across its radius here) stands on it.
            box.size = new Vector2(1, 0.6f);
            box.offset = new Vector2(0, 0.2f);
            var feet = player.AddComponent<CircleCollider2D>();
            feet.radius = 0.25f;
            feet.offset = new Vector2(0, -0.25f);
            feet.sharedMaterial = smooth;
        }
        lastX = Position.x;
        Look();
    }

    static Sprite white;
    static Transform level;

    static GameObject Sprite(string name, float x, float y, float w, float h, Color c, int order, bool solid)
    {
        if (white == null)
        {
            var tex = new Texture2D(4, 4);
            for (int i = 0; i < 16; i++) tex.SetPixel(i % 4, i / 4, Color.white);
            tex.Apply();
            white = UnityEngine.Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
        }
        var g = new GameObject(name);
        g.transform.position = new Vector3(x, y, 0);
        g.transform.localScale = new Vector3(w, h, 1);
        if (level != null) g.transform.SetParent(level, true);
        var r = g.AddComponent<SpriteRenderer>();
        r.sprite = white;
        r.color = c;
        r.sortingOrder = order;
        if (solid) g.AddComponent<BoxCollider2D>().size = Vector2.one;
        return g;
    }

    public void Step(float dt)
    {
        var plan = Plan[Mathf.Min(step, Plan.Length - 1)];
        float x = Position.x, go = 0;
        bool leap = false;
        if (plan.door)
        {
            body.position = new Vector2(plan.x, 0.8f);
            body.transform.position = new Vector3(plan.x, 0.8f, 0);
            step++;
        }
        else if (plan.wait > 0)
        {
            waited += dt;
            // Hops on the spot in the second half of a wait of four.
            if (plan.wait == 4 && waited > 2 && (hop -= dt) < 0) { leap = true; hop = 1.1f; }
            if (waited > plan.wait) { waited = 0; step++; }
        }
        else if (Mathf.Abs(plan.x - x) < 0.15f) step++;
        else
        {
            go = Mathf.Sign(plan.x - x);
            foreach (float at in go > 0 ? Right : Left)
                if ((lastX - at) * go < 0 && (x - at) * go >= 0) leap = true;
        }
        lastX = x;
        var v = body.velocity;
        body.velocity = new Vector2(go * Speed, leap ? Leap : v.y);
        Look();
    }

    void Look()
    {
        float back = cam.orthographic ? 10 : 38;
        cam.transform.position = new Vector3(Position.x + 1, 3, -back);
    }
}
