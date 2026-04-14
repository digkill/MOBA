using Godot;

namespace AetherSurge.Props;

public partial class AutoPlayImportedAnimation : Node3D
{
	[Export] public string PreferredAnimation { get; set; } = "";
	[Export] public string PreferredAnimations { get; set; } = "";
	[Export] public bool PlayAllAnimations { get; set; } = false;

	public override void _Ready()
	{
		CallDeferred(nameof(PlayImportedAnimations));
	}

	void PlayImportedAnimations()
	{
		var players = FindAnimationPlayers(this);
		if (players.Count == 0)
		{
			GD.PushWarning($"{Name}: AnimationPlayer not found in imported scene.");
			return;
		}

		foreach (var player in players)
		{
			var animationList = player.GetAnimationList();
			if (animationList.Length == 0)
				continue;

			if (PlayAllAnimations)
				PlayAllOnPlayer(player, animationList);
			else if (!string.IsNullOrWhiteSpace(PreferredAnimations))
				PlaySelectedOnPlayer(player, animationList, ParsePreferredAnimations());
			else
				PlaySingleOnPlayer(player, ResolveAnimationName(animationList));
		}
	}

	void PlaySingleOnPlayer(AnimationPlayer player, string animationName)
	{
		var animation = player.GetAnimation(animationName);
		if (animation != null)
			animation.LoopMode = Animation.LoopModeEnum.Linear;

		player.Play(animationName);
		player.Advance(0);
	}

	void PlayAllOnPlayer(AnimationPlayer player, string[] animationList)
	{
		var parent = player.GetParent();
		if (parent == null)
		{
			PlaySingleOnPlayer(player, ResolveAnimationName(animationList));
			return;
		}

		for (int i = 0; i < animationList.Length; i++)
		{
			var targetPlayer = i == 0 ? player : player.Duplicate() as AnimationPlayer;
			if (targetPlayer == null)
				continue;

			if (i > 0)
			{
				targetPlayer.Name = $"{player.Name}_Auto_{i}";
				targetPlayer.SetMeta("autoplay_duplicate", true);
				parent.AddChild(targetPlayer);
			}

			PlaySingleOnPlayer(targetPlayer, animationList[i]);
		}
	}

	void PlaySelectedOnPlayer(AnimationPlayer player, string[] animationList, string[] selectedAnimations)
	{
		var parent = player.GetParent();
		if (parent == null || selectedAnimations.Length == 0)
		{
			PlaySingleOnPlayer(player, ResolveAnimationName(animationList));
			return;
		}

		int playerIndex = 0;
		foreach (var requestedName in selectedAnimations)
		{
			var resolvedName = ResolveAnimationName(animationList, requestedName);
			var targetPlayer = playerIndex == 0 ? player : player.Duplicate() as AnimationPlayer;
			if (targetPlayer == null)
				continue;

			if (playerIndex > 0)
			{
				targetPlayer.Name = $"{player.Name}_Selected_{playerIndex}";
				targetPlayer.SetMeta("autoplay_duplicate", true);
				parent.AddChild(targetPlayer);
			}

			PlaySingleOnPlayer(targetPlayer, resolvedName);
			playerIndex++;
		}
	}

	string ResolveAnimationName(string[] animationList)
	{
		return ResolveAnimationName(animationList, PreferredAnimation);
	}

	string ResolveAnimationName(string[] animationList, string preferredAnimation)
	{
		if (!string.IsNullOrWhiteSpace(preferredAnimation))
		{
			foreach (var candidate in animationList)
			{
				if (candidate == preferredAnimation ||
					candidate.EndsWith("/" + preferredAnimation) ||
					candidate.EndsWith(preferredAnimation))
					return candidate;
			}

			GD.PushWarning($"{Name}: preferred animation '{preferredAnimation}' not found. Using '{animationList[0]}'.");
		}

		return animationList[0];
	}

	string[] ParsePreferredAnimations()
	{
		return PreferredAnimations
			.Split(',', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries);
	}

	static System.Collections.Generic.List<AnimationPlayer> FindAnimationPlayers(Node root)
	{
		var players = new System.Collections.Generic.List<AnimationPlayer>();
		CollectAnimationPlayers(root, players);
		return players;
	}

	static void CollectAnimationPlayers(Node root, System.Collections.Generic.List<AnimationPlayer> players)
	{
		if (root is AnimationPlayer player && !player.HasMeta("autoplay_duplicate"))
			players.Add(player);

		foreach (Node child in root.GetChildren())
			CollectAnimationPlayers(child, players);
	}
}
