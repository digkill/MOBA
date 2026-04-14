using Godot;
using System.Collections.Generic;
using AetherSurge.Core;

namespace AetherSurge.Camera;

/// <summary>
/// Dota 2-accurate isometric RTS camera for desktop.
///
/// Controls:
///   Edge pan        — move mouse to screen edges
///   Arrows          — keyboard pan
///   Camera grip     — hold middle mouse button + drag (grabs the world)
///   Scroll wheel    — zoom in/out with smooth lerp
///   F1              — center on hero (select hero)
///   Double-click F1 — snap + follow hero
///   Space           — hold to follow hero, release to stay
///
/// With <see cref="FollowHeroByDefault"/>, the pivot tracks the hero until the player pans, edge-scrolls, grips, or zooms (breaks follow).
/// Pan speed scales with zoom level (further zoom → faster pan).
/// </summary>
public partial class GameCamera : Camera3D
{
	public static GameCamera? Instance { get; private set; }

	// ── Tuning knobs (match Dota 2 defaults) ──
	[Export] public float BasePanSpeed { get; set; } = 45f;
	[Export] public float EdgePanZone { get; set; } = 22f;
	[Export] public float EdgePanAccelZone { get; set; } = 8f;
	[Export] public float EdgePanMaxMultiplier { get; set; } = 1.6f;
	[Export] public float KeyPanMultiplier { get; set; } = 1.0f;
	[Export] public float GripSensitivity { get; set; } = 0.18f;
	[Export] public float ZoomStep { get; set; } = 2.5f;
	[Export] public float ZoomSmoothing { get; set; } = 10f;
	[Export] public float MinHeight { get; set; } = 14f;
	[Export] public float MaxHeight { get; set; } = 95f;
	[Export] public float DefaultHeight { get; set; } = 52f;
	/// <summary>Wider FOV shows more of the map at once (typical RTS).</summary>
	[Export] public float FieldOfViewDegrees { get; set; } = 78f;
	[Export] public float CameraPitch { get; set; } = 60f; // degrees from horizontal
	[Export] public float CameraYaw { get; set; } = 45f;
	[Export] public float SnapSpeed { get; set; } = 14f;
	/// <summary>RTS follow: pivot tracks the hero; edge pan / grip / keys break follow until F1 double-tap or this is set again.</summary>
	[Export] public bool FollowHeroByDefault { get; set; } = true;

	// ── State ──
	Vector3 _pivot; // ground-level look-at point
	float _targetHeight;
	float _currentHeight;
	bool _isGripping;
	bool _isFollowing;
	bool _isSnapping; // animated jump to target
	bool _followLocked;
	Vector3 _snapTarget;
	Node3D? _heroTarget;
	double _lastF1Time;
	const double DoubleTapWindow = 0.35;
	float _shakeTimeRemaining;
	float _shakeStrength;
	Vector3 _shakeOffset;
	float _lastProcessDelta;

	// Used to detect if edge pan is blocked by UI (minimap area, HUD)
	Rect2 _minimapRect;
	bool _edgePanEnabled = true;

	public override void _Ready()
	{
		Instance = this;
		Current = true;
		Near = 0.05f;
		Far = 2500f;
		Projection = ProjectionType.Perspective;
		Fov = FieldOfViewDegrees;
		_targetHeight = DefaultHeight;
		_currentHeight = DefaultHeight;
		_pivot = Vector3.Zero;
		ApplyTransform();
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		_lastProcessDelta = dt;

		// Zoom smoothing
		_currentHeight = Mathf.Lerp(_currentHeight, _targetHeight, ZoomSmoothing * dt);

		// Pan speed scales with zoom: at max zoom speed is 1.5×, at min zoom 0.6×
		float zoomRatio = (_currentHeight - MinHeight) / (MaxHeight - MinHeight);
		float panSpeed = BasePanSpeed * (0.6f + zoomRatio * 0.9f);

		// Animated snap (e.g. double-tap F1)
		if (_isSnapping)
		{
			_pivot = _pivot.Lerp(_snapTarget, SnapSpeed * dt);
			if (_pivot.DistanceTo(_snapTarget) < 0.3f)
			{
				_pivot = _snapTarget;
				_isSnapping = false;
			}
		}

		bool holdFollow = Godot.Input.IsPhysicalKeyPressed(Key.Space);
		if (holdFollow && _heroTarget != null && IsInstanceValid(_heroTarget))
		{
			_isFollowing = true;
			_isSnapping = false;
		}
		else if (!holdFollow && !_followLocked)
		{
			_isFollowing = false;
		}

		// Follow mode
		if (_isFollowing && _heroTarget != null && IsInstanceValid(_heroTarget))
		{
			_pivot = _heroTarget.GlobalPosition;
		}

		// Keyboard pan
		HandleKeyboardPan(dt, panSpeed);

		// Edge pan (only when not gripping and not following)
		if (_edgePanEnabled && !_isGripping && !_isFollowing)
			HandleEdgePan(dt, panSpeed);

		ClampPivot();
		ApplyTransform();
	}

	public override void _ExitTree()
	{
		if (Instance == this)
			Instance = null;
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton mb)
			HandleMouseButton(mb);
		else if (@event is InputEventMouseMotion mm && _isGripping)
			HandleGrip(mm);

		// F1 — center / follow hero
		if (@event.IsActionPressed("center_hero"))
			HandleCenterHero();
	}

	// ── Keyboard Pan ──

	void HandleKeyboardPan(float dt, float panSpeed)
	{
		Vector3 forward = GetGroundForward();
		Vector3 right = GetGroundRight();
		var dir = Vector3.Zero;

		if (Godot.Input.IsActionPressed("camera_up"))    dir += forward;
		if (Godot.Input.IsActionPressed("camera_down"))  dir -= forward;
		if (Godot.Input.IsActionPressed("camera_left"))  dir -= right;
		if (Godot.Input.IsActionPressed("camera_right")) dir += right;

		if (dir == Vector3.Zero) return;

		BreakFollow();
		_pivot += dir.Normalized() * panSpeed * KeyPanMultiplier * dt;
	}

	// ── Edge Pan (Dota 2 style: accelerates near very edge) ──

	void HandleEdgePan(float dt, float panSpeed)
	{
		var vp = GetViewport();
		if (vp == null) return;
		var mouse = vp.GetMousePosition();
		var screen = vp.GetVisibleRect().Size;

		// Block edge pan when mouse is over minimap
		if (_minimapRect.HasPoint(mouse)) return;

		Vector3 forward = GetGroundForward();
		Vector3 right = GetGroundRight();
		var dir = Vector3.Zero;
		float accel = 1f;

		if (mouse.X <= EdgePanZone)
		{
			dir -= right;
			if (mouse.X <= EdgePanAccelZone) accel = EdgePanMaxMultiplier;
		}
		else if (mouse.X >= screen.X - EdgePanZone)
		{
			dir += right;
			if (mouse.X >= screen.X - EdgePanAccelZone) accel = EdgePanMaxMultiplier;
		}

		if (mouse.Y <= EdgePanZone)
		{
			dir += forward;
			if (mouse.Y <= EdgePanAccelZone) accel = EdgePanMaxMultiplier;
		}
		else if (mouse.Y >= screen.Y - EdgePanZone)
		{
			dir -= forward;
			if (mouse.Y >= screen.Y - EdgePanAccelZone) accel = EdgePanMaxMultiplier;
		}

		if (dir == Vector3.Zero) return;

		BreakFollow();
		_pivot += dir.Normalized() * panSpeed * accel * dt;
	}

	// ── Mouse Button (zoom + grip) ──

	void HandleMouseButton(InputEventMouseButton mb)
	{
		switch (mb.ButtonIndex)
		{
			// Scroll zoom (Dota 2: centered on cursor world position)
			case MouseButton.WheelUp:
				ZoomTowardCursor(mb.Position, -ZoomStep);
				break;
			case MouseButton.WheelDown:
				ZoomTowardCursor(mb.Position, ZoomStep);
				break;

			// Middle mouse = camera grip
			case MouseButton.Middle:
				_isGripping = mb.Pressed;
				if (mb.Pressed) BreakFollow();
				break;
		}
	}

	// Zoom toward cursor (Dota 2 behaviour: zoom shifts pivot toward/away from cursor)
	void ZoomTowardCursor(Vector2 screenPos, float delta)
	{
		float oldHeight = _targetHeight;
		_targetHeight = Mathf.Clamp(_targetHeight + delta, MinHeight, MaxHeight);
		float actualDelta = _targetHeight - oldHeight;
		if (Mathf.Abs(actualDelta) < 0.01f) return;

		var worldPos = ScreenToGround(screenPos);
		if (!worldPos.HasValue) return;

		// Shift pivot toward cursor proportionally to zoom change
		float ratio = actualDelta / oldHeight * 0.35f;
		Vector3 toCursor = worldPos.Value - _pivot;
		_pivot += toCursor * ratio;
	}

	// ── Camera Grip (middle-mouse drag, inverted = grab world) ──

	void HandleGrip(InputEventMouseMotion mm)
	{
		float scale = _currentHeight * GripSensitivity * 0.01f;
		_pivot += (-GetGroundRight() * mm.Relative.X + GetGroundForward() * mm.Relative.Y) * scale;
	}

	// ── Center / Follow Hero ──

	void HandleCenterHero()
	{
		double now = Time.GetTicksMsec() / 1000.0;
		double elapsed = now - _lastF1Time;
		_lastF1Time = now;

		if (_heroTarget == null || !IsInstanceValid(_heroTarget)) return;

		if (elapsed < DoubleTapWindow)
		{
			// Double-tap F1 → follow mode
			_isFollowing = true;
			_isSnapping = false;
			_followLocked = true;
			_pivot = _heroTarget.GlobalPosition;
		}
		else
		{
			// Single F1 → smooth snap to hero
			_isSnapping = true;
			_snapTarget = _heroTarget.GlobalPosition;
			_isFollowing = false;
			_followLocked = false;
		}
	}

	// ── Helpers ──

	void BreakFollow()
	{
		_isFollowing = false;
		_isSnapping = false;
		_followLocked = false;
	}

	void ClampPivot()
	{
		float h = GameConfig.MapHalf;
		_pivot.X = Mathf.Clamp(_pivot.X, -h, h);
		_pivot.Z = Mathf.Clamp(_pivot.Z, -h, h);
		_pivot.Y = 0;
	}

	void ApplyTransform()
	{
		if (!IsInsideTree())
			return;
		float pitch = Mathf.DegToRad(CameraPitch);
		float yaw = Mathf.DegToRad(CameraYaw);
		float planarDistance = _currentHeight * Mathf.Cos(pitch);
		var offset = new Vector3(
			Mathf.Sin(yaw) * planarDistance,
			_currentHeight * Mathf.Sin(pitch),
			Mathf.Cos(yaw) * planarDistance
		);
		UpdateShakeOffset();
		GlobalPosition = _pivot + offset + _shakeOffset;
		LookAt(_pivot, Vector3.Up);
	}

	void UpdateShakeOffset()
	{
		if (_shakeTimeRemaining <= 0f || _shakeStrength <= 0f)
		{
			_shakeOffset = Vector3.Zero;
			return;
		}

		_shakeTimeRemaining = Mathf.Max(0f, _shakeTimeRemaining - _lastProcessDelta);
		float falloff = Mathf.Clamp(_shakeTimeRemaining, 0f, 1f);
		float magnitude = _shakeStrength * falloff;
		_shakeOffset = new Vector3(
			(float)GD.RandRange(-magnitude, magnitude),
			(float)GD.RandRange(-magnitude * 0.5f, magnitude * 0.5f),
			(float)GD.RandRange(-magnitude, magnitude));
	}

	Vector3 GetGroundForward()
	{
		Vector3 forward = -GlobalBasis.Z;
		forward.Y = 0;
		return forward.Normalized();
	}

	Vector3 GetGroundRight()
	{
		Vector3 right = GlobalBasis.X;
		right.Y = 0;
		return right.Normalized();
	}

	// ── Public API ──

	public void SetHeroTarget(Node3D? target)
	{
		_heroTarget = target;
		if (target != null && FollowHeroByDefault && IsInstanceValid(target))
			BeginFollowingHero();
	}

	/// <summary>Locks camera pivot to hero until user pans/zoom-grips or presses middle mouse.</summary>
	public void BeginFollowingHero()
	{
		if (_heroTarget == null || !IsInstanceValid(_heroTarget))
			return;
		_isFollowing = true;
		_followLocked = true;
		_isSnapping = false;
		_pivot = new Vector3(_heroTarget.GlobalPosition.X, 0, _heroTarget.GlobalPosition.Z);
		ClampPivot();
	}

	public void JumpTo(Vector3 worldPos, bool breakFollow = true)
	{
		if (breakFollow)
			BreakFollow();
		_pivot = new Vector3(worldPos.X, 0, worldPos.Z);
		ClampPivot();
	}

	/// <summary>
	/// Sets horizontal camera yaw so the view looks from the pivot toward <paramref name="worldDirection"/> on the XZ plane
	/// (matches RTS "forward" toward the enemy ancient from the fountain).
	/// </summary>
	public void SetYawTowardWorldDirection(Vector3 worldDirection)
	{
		var d = worldDirection;
		d.Y = 0f;
		if (d.LengthSquared() < 1e-6f)
			return;
		d = d.Normalized();
		// Horizontal look-from-camera toward pivot aligns with (-sin(yaw), -cos(yaw)) on XZ; match to d.
		CameraYaw = Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z));
		ApplyTransform();
	}

	public void SmoothJumpTo(Vector3 worldPos)
	{
		BreakFollow();
		_isSnapping = true;
		_snapTarget = new Vector3(worldPos.X, 0, worldPos.Z);
	}

	public void CenterOnHero()
	{
		HandleCenterHero();
	}

	public void SetMinimapScreenRect(Rect2 rect) => _minimapRect = rect;
	public void SetEdgePanEnabled(bool enabled) => _edgePanEnabled = enabled;
	public void TriggerScreenShake(float strength = 0.6f, float duration = 0.35f)
	{
		_shakeStrength = Mathf.Max(_shakeStrength, strength);
		_shakeTimeRemaining = Mathf.Max(_shakeTimeRemaining, duration);
	}

	public void TriggerScreenShakeAt(Vector3 worldPosition, float maxStrength = 1.2f, float duration = 0.4f, float maxDistance = 48f)
	{
		float distance = GlobalPosition.DistanceTo(worldPosition);
		float falloff = 1f - Mathf.Clamp(distance / Mathf.Max(1f, maxDistance), 0f, 1f);
		if (falloff <= 0f)
			return;

		TriggerScreenShake(maxStrength * falloff, duration);
	}

	public Vector3 GetPivot() => _pivot;
	public float GetCurrentHeight() => _currentHeight;
	public float GetMinHeight() => MinHeight;
	public float GetMaxHeight() => MaxHeight;

	/// <summary>
	/// Projects the cursor onto the gameplay navigation plane (Y=0).
	/// Movement and command logic in this project are planar, so raycasting imported map geometry causes bad targets.
	/// </summary>
	public Vector3? ScreenToGround(Vector2 screenPos)
	{
		var origin = ProjectRayOrigin(screenPos);
		var dir = ProjectRayNormal(screenPos);
		var plane = new Plane(Vector3.Up, 0f);
		return plane.IntersectsRay(origin, dir);
	}

	/// <summary>
	/// Approximate visible ground rect at current zoom (for minimap viewport frame).
	/// </summary>
	public Rect2 GetVisibleGroundRect()
	{
		var vp = GetViewport();
		if (vp == null) return new Rect2();
		var sz = vp.GetVisibleRect().Size;

		var tl = ScreenToGround(Vector2.Zero);
		var tr = ScreenToGround(new Vector2(sz.X, 0));
		var bl = ScreenToGround(new Vector2(0, sz.Y));
		var br = ScreenToGround(sz);

		if (!tl.HasValue || !br.HasValue || !tr.HasValue || !bl.HasValue)
			return new Rect2(_pivot.X - 20, _pivot.Z - 15, 40, 30);

		float minX = Mathf.Min(Mathf.Min(tl.Value.X, tr.Value.X), Mathf.Min(bl.Value.X, br.Value.X));
		float maxX = Mathf.Max(Mathf.Max(tl.Value.X, tr.Value.X), Mathf.Max(bl.Value.X, br.Value.X));
		float minZ = Mathf.Min(Mathf.Min(tl.Value.Z, tr.Value.Z), Mathf.Min(bl.Value.Z, br.Value.Z));
		float maxZ = Mathf.Max(Mathf.Max(tl.Value.Z, tr.Value.Z), Mathf.Max(bl.Value.Z, br.Value.Z));

		return new Rect2(minX, minZ, maxX - minX, maxZ - minZ);
	}
}
