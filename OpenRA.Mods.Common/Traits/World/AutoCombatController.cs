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
	[Desc("Automation helper that defends the base, gathers an attack group and sends it against enemy buildings.")]
	public class AutoCombatControllerInfo : TraitInfo
	{
		[Desc("Ticks between orders.")]
		public readonly int Interval = 125;

		[Desc("Radius (cells) around the home location that is considered the base.")]
		public readonly int DefenseRadius = 22;

		[Desc("Idle combat units kept at home as defenders.")]
		public readonly int DefendersToKeep = 10;

		[Desc("Minimum surplus units before an attack is launched.")]
		public readonly int AttackGroupSize = 20;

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

			var allCombat = world.Actors
				.Where(a => a.Owner == player && !a.IsDead && a.TraitOrDefault<Mobile>() != null && a.TraitsImplementing<AttackBase>().Any())
				.ToArray();

			var units = allCombat.Where(a => a.IsIdle).ToArray();

			var enemyBuildings = world.Actors
				.Where(a => a.Owner != null && a.Owner != player && !a.Owner.Spectating && !a.IsDead && a.Info.HasTraitInfo<BuildingInfo>())
				.ToArray();

			Log.Write("debug", $"AutoCombat: total={allCombat.Length} idle={units.Length} enemyBuildings={enemyBuildings.Length} threshold={info.DefendersToKeep + info.AttackGroupSize}");

			if (units.Length == 0)
				return;

			var home = world.Map.CenterOfCell(player.HomeLocation);
			var threat = world.Actors
				.Where(a => a.Owner != null && a.Owner != player && !a.Owner.Spectating && !a.IsDead && a.TraitsImplementing<AttackBase>().Any())
				.Where(a => (a.CenterPosition - home).LengthSquared < info.DefenseRadius * info.DefenseRadius * 1024 * 1024)
				.OrderBy(a => (a.CenterPosition - home).LengthSquared)
				.FirstOrDefault();

			// Defend the base with everything when enemies get close.
			if (threat != null)
			{
				world.IssueOrder(new Order("AttackMove", null, Target.FromCell(world, threat.Location), false, groupedActors: units));
				return;
			}

			// Keep a home guard and only attack with a real group.
			if (units.Length <= info.DefendersToKeep + info.AttackGroupSize)
				return;

			var attackers = units.Skip(info.DefendersToKeep).ToArray();
			var target = enemyBuildings
				.OrderBy(a => (a.CenterPosition - home).LengthSquared)
				.FirstOrDefault();

			if (target == null)
				return;

			Log.Write("debug", $"AutoCombat: attacking with {attackers.Length} units at {target.Location}");
			world.IssueOrder(new Order("AttackMove", null, Target.FromCell(world, target.Location), false, groupedActors: attackers));
		}
	}
}
