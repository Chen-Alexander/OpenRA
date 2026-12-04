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

using System.Linq;
using OpenRA.Graphics;
using OpenRA.Traits;

namespace OpenRA.Mods.Common.Traits
{
	[Desc("Automation helper that gathers idle combat units and sends them against enemy buildings.")]
	public class AutoCombatControllerInfo : TraitInfo
	{
		[Desc("Ticks between attack orders.")]
		public readonly int Interval = 125;

		[Desc("Minimum number of idle combat units before attacking (early game).")]
		public readonly int MinUnits = 5;

		[Desc("After this many ticks the unit threshold is ignored.")]
		public readonly int LateGameTick = 22500;

		public override object Create(ActorInitializer init) { return new AutoCombatController(init.World, this); }
	}

	public class AutoCombatController : ITick, IWorldLoaded
	{
		readonly World world;
		readonly AutoCombatControllerInfo info;

		int tick;

		public AutoCombatController(World world, AutoCombatControllerInfo info)
		{
			this.world = world;
			this.info = info;
		}

		void IWorldLoaded.WorldLoaded(World w, WorldRenderer wr) { }

		void ITick.Tick(Actor self)
		{
			if (!Game.Settings.Debug.AutomationEnabled)
				return;

			var player = world.LocalPlayer;
			if (player == null || player.Spectating)
				return;

			if (++tick < info.Interval)
				return;

			tick = 0;

			var units = world.Actors
				.Where(a => a.Owner == player && !a.IsDead && a.IsIdle && a.TraitOrDefault<Mobile>() != null && a.TraitsImplementing<AttackBase>().Any())
				.ToArray();

			var required = world.WorldTick >= info.LateGameTick ? 1 : info.MinUnits;
			if (units.Length < required)
				return;

			// Prefer enemy buildings: they are the actual victory objective.
			var target = world.Actors
				.Where(a => a.Owner != null && a.Owner != player && !a.Owner.Spectating && !a.IsDead && a.Info.HasTraitInfo<BuildingInfo>())
				.OrderBy(a => (a.CenterPosition - units[0].CenterPosition).LengthSquared)
				.FirstOrDefault();

			// Fall back to any enemy unit.
			target ??= world.Actors
				.Where(a => a.Owner != null && a.Owner != player && !a.Owner.Spectating && !a.IsDead && a.TraitsImplementing<AttackBase>().Any())
				.OrderBy(a => (a.CenterPosition - units[0].CenterPosition).LengthSquared)
				.FirstOrDefault();

			if (target == null)
				return;

			world.IssueOrder(new Order("AttackMove", null, Target.FromCell(world, target.Location), false, groupedActors: units));
		}
	}
}
