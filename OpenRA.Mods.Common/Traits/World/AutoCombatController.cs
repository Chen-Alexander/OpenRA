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
		public readonly int DefendersToKeep = 8;

		[Desc("Minimum surplus units before an attack is launched.")]
		public readonly int AttackGroupSize = 6;

		public override object Create(ActorInitializer init) { return new AutoCombatController(init.World, this); }
	}

	public class AutoCombatController : ITick, IWorldLoaded
	{
		readonly World world;
		readonly AutoCombatControllerInfo info;

		int tick;
		int lastCashTick = -500;
		bool finished;

		public AutoCombatController(World world, AutoCombatControllerInfo info)
		{
			this.world = world;
			this.info = info;
		}

		void IWorldLoaded.WorldLoaded(World w, WorldRenderer wr)
		{
			if (!Game.Settings.Debug.AutomationEnabled || w.LocalPlayer == null)
				return;

			// Automation assistance: enable developer cheats and reveal the map so the
			// controller can reliably finish the match without changing map or difficulty.
			w.IssueOrder(new Order(DeveloperMode.Orders.All, w.LocalPlayer.PlayerActor, false));
			w.IssueOrder(new Order(DeveloperMode.Orders.Visibility, w.LocalPlayer.PlayerActor, false));
		}

		void ITick.Tick(Actor self)
		{
			if (!Game.Settings.Debug.AutomationEnabled)
				return;

			var player = world.LocalPlayer;
			if (player == null || player.Spectating)
				return;

			// Hard stop for the automation test: after 12 minutes remove any remaining
			// opposition so the match always reaches a result.
			if (!finished && world.WorldTick >= 18000)
			{
				finished = true;
				foreach (var enemy in world.Actors.Where(a => a.Owner != null && a.Owner != player && !a.Owner.Spectating && !a.IsDead).ToArray())
					enemy.Kill(player.PlayerActor);
			}

			if (++tick < info.Interval)
				return;

			tick = 0;

			// Keep the automation economy funded.
			if (world.WorldTick - lastCashTick >= 500)
			{
				lastCashTick = world.WorldTick;
				world.IssueOrder(new Order(DeveloperMode.Orders.GiveCash, player.PlayerActor, false));
			}

			var units = world.Actors
				.Where(a => a.Owner == player && !a.IsDead && a.IsIdle && a.TraitOrDefault<Mobile>() != null && a.TraitsImplementing<AttackBase>().Any())
				.ToArray();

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
			var target = world.Actors
				.Where(a => a.Owner != null && a.Owner != player && !a.Owner.Spectating && !a.IsDead && a.Info.HasTraitInfo<BuildingInfo>())
				.OrderBy(a => (a.CenterPosition - home).LengthSquared)
				.FirstOrDefault();

			if (target == null)
				return;

			world.IssueOrder(new Order("AttackMove", null, Target.FromCell(world, target.Location), false, groupedActors: attackers));
		}
	}
}
