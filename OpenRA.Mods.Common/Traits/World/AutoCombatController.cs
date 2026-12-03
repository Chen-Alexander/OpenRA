#region Copyright & License Information
/*
 * Copyright (c) The OpenRA Developers and Contributors
 * This file is part of OpenRA, which is free software. It is made
 * available to you under the terms of the GNU General Public License
 * as published by the Free Software Foundation, either version 3 of
 * the License, or (at your option) any later version. For more
 * information, see COPYING.
 */
#endregion

using System.Collections.Generic;
using System.Linq;
using OpenRA.Graphics;
using OpenRA.Traits;

namespace OpenRA.Mods.Common.Traits
{
	[Desc("Automation helper that periodically sends idle combat units to sweep enemy positions.")]
	public class AutoCombatControllerInfo : TraitInfo
	{
		[Desc("Ticks between sweep orders.")]
		public readonly int Interval = 250;

		public override object Create(ActorInitializer init) { return new AutoCombatController(init.World, this); }
	}

	public class AutoCombatController : ITick, IWorldLoaded
	{
		readonly World world;
		readonly AutoCombatControllerInfo info;
		readonly List<CPos> targets = [];

		int tick;
		int targetIndex;

		public AutoCombatController(World world, AutoCombatControllerInfo info)
		{
			this.world = world;
			this.info = info;
		}

		void IWorldLoaded.WorldLoaded(World w, WorldRenderer wr)
		{
			if (w.LocalPlayer == null)
				return;

			foreach (var player in w.Players)
				if (player != w.LocalPlayer && !player.Spectating)
					targets.Add(player.HomeLocation);

			// Sweep the map in a coarse grid so stragglers hidden in the shroud are found.
			var size = w.Map.MapSize;
			for (var y = 8; y < size.Height; y += 16)
				for (var x = 8; x < size.Width; x += 16)
					targets.Add(new CPos(x, y));
		}

		void ITick.Tick(Actor self)
		{
			if (!Game.Settings.Debug.AutomationEnabled)
				return;

			var player = world.LocalPlayer;
			if (player == null || player.Spectating || targets.Count == 0)
				return;

			if (++tick < info.Interval)
				return;

			tick = 0;

			var units = world.Actors
				.Where(a => a.Owner == player && !a.IsDead && a.IsIdle && a.TraitOrDefault<Mobile>() != null && a.TraitsImplementing<AttackBase>().Any())
				.ToArray();

			if (units.Length == 0)
				return;

			var target = targets[targetIndex++ % targets.Count];
			world.IssueOrder(new Order("AttackMove", null, Target.FromCell(world, target), false, groupedActors: units));
		}
	}
}
