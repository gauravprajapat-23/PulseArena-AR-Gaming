import unittest

from tools.online_simulation import Room


class OnlinePlanTest(unittest.TestCase):
    def setUp(self):
        self.room = Room()
        self.a = self.room.authenticate("alice")
        self.b = self.room.authenticate("bob")
        self.c = self.room.authenticate("charlie")
        self.room.create(self.a, "asia")

    def join(self):
        self.room.join(self.b, self.room.invite(self.a, "bob"), "asia")

    def start(self):
        self.join()
        self.room.ready(self.a, True)
        self.room.ready(self.b, True)
        self.room.start(self.a)

    def clear(self, solo=False):
        self.start()
        for i in range(20):
            player = self.a if solo or i % 2 == 0 else self.b
            self.room.hit(player, i + 1 if solo else i // 2 + 1, i + 1)
            self.room.advance(400)
        self.assertEqual(self.room.phase, "cleared")

    def reject(self, action, *args):
        with self.assertRaises(ValueError):
            action(*args)

    def test_bound_single_use_invite(self):
        room = self.room
        self.reject(Room().create, self.a, "asia")
        self.reject(Room().create, object(), "asia")
        self.reject(room.invite, self.c, "bob")
        token = room.invite(self.a, "bob")
        self.reject(room.join, self.c, token, "asia")
        self.reject(room.join, self.b, token, "europe")
        self.reject(room.join, self.b, object(), "asia")
        room.join(self.b, token, "asia")
        self.reject(room.join, self.b, token, "asia")
        self.reject(room.invite, self.a, "bob")

    def test_region_and_capacity(self):
        other = Room()
        self.reject(other.create, other.authenticate("alice"), "unknown")
        self.join()
        for name, session in (("charlie", self.c), ("dan", self.room.authenticate("dan"))):
            self.room.join(session, self.room.invite(self.a, name), "asia")
        self.reject(self.room.invite, self.a, "eve")

    def test_invite_lobby_and_session_expiry(self):
        token = self.room.invite(self.a, "bob")
        self.room.advance(30_000)
        self.reject(self.room.join, self.b, token, "asia")
        self.room.advance(30_000)
        self.reject(self.room.invite, self.a, "bob")
        self.room.advance(120_000)
        self.reject(self.room.delete, self.a)

    def test_owner_requires_two_ready_members_and_locks_roster(self):
        room = self.room
        room.ready(self.a, True)
        self.reject(room.start, self.a)
        self.join()
        self.reject(room.start, self.a)
        self.reject(room.ready, self.b, (1, 2, 3))
        room.ready(self.b, True)
        token = room.invite(self.a, "charlie")
        self.reject(room.start, self.b)
        room.start(self.a)
        self.reject(room.join, self.c, token, "asia")
        room.ready(self.b, False)
        self.reject(room.hit, self.a, 1, 1)

    def test_shared_objective_order_and_cooldown(self):
        room = self.room
        self.start()
        self.reject(room.hit, self.c, 1, 1)
        for seq, target in ((1, True), (True, 1), (2, 1), (1, 2), (1, {"score": 2000})):
            self.reject(room.hit, self.a, seq, target)
        room.hit(self.a, 1, 1)
        self.reject(room.hit, self.b, 1, 1)
        room.advance(399)
        self.reject(room.hit, self.a, 2, 2)
        room.advance(1)
        self.reject(room.hit, self.a, 1, 2)
        room.hit(self.a, 2, 2)
        self.assertEqual(room.snapshot(self.b)["target"], 3)

    def test_reconnect_keeps_objectives_sequence_and_cooldown(self):
        room = self.room
        self.start()
        room.hit(self.a, 1, 1)
        room.disconnect(self.a)
        self.reject(room.hit, self.b, 1, 2)
        self.reject(room.resume, self.c)
        self.reject(room.resume, self.a)
        new = room.authenticate("alice")
        self.assertEqual(room.resume(new), dict(wave=1, target=2, sequence=2, remaining_ms=90_000))
        self.reject(room.resume, new)
        self.reject(room.hit, new, 2, 2)
        room.ready(new, True)
        self.reject(room.hit, new, 2, 2)
        room.advance(400)
        room.hit(new, 2, 2)

    def test_grace_cannot_be_extended_by_login(self):
        self.start()
        self.room.disconnect(self.b)
        self.room.advance(9_999)
        new = self.room.authenticate("bob")
        self.room.advance(1)
        self.reject(self.room.resume, new)
        self.assertEqual(self.room.phase, "expired")

    def test_timeout_excludes_partial_result(self):
        self.room.publish(self.a, True)
        self.start()
        self.room.hit(self.a, 1, 1)
        self.room.advance(90_000)
        self.reject(self.room.hit, self.b, 1, 2)
        self.assertEqual(self.room.ranking(), [])

    def test_solo_carry_excluded(self):
        self.room.publish(self.a, True)
        self.clear(solo=True)
        self.assertEqual(self.room.ranking(), [])

    def test_private_by_default_no_retroactive_publication(self):
        self.room.publish(self.a, True)
        self.clear()
        self.reject(self.room.hit, self.a, 11, 21)
        self.reject(self.room.publish, self.b, True)
        self.assertEqual(self.room.ranking(), [(1, "Pilot-1", 1000)])
        self.room.publish(self.a, False)
        self.assertEqual(self.room.ranking(), [])

    def test_ties_review_and_deletion(self):
        room = self.room
        room.publish(self.a, True)
        room.publish(self.b, True)
        self.clear()
        self.reject(room.report, self.a, "Pilot-1")
        room.report(self.b, "Pilot-1")
        room.report(self.b, "Pilot-1")
        self.assertEqual(room.ranking(), [(1, "Pilot-1", 1000), (1, "Pilot-2", 1000)])
        self.reject(room.moderate, "bob")
        room.moderate("alice")
        self.reject(room.authenticate, "alice")
        self.assertEqual(room.ranking(), [(1, "Pilot-2", 1000)])
        room.delete(self.b)
        self.assertEqual(room.ranking(), [])
        self.reject(room.delete, self.b)

    def test_delete_mid_round_revokes_membership(self):
        self.start()
        self.room.delete(self.b)
        self.assertEqual(self.room.phase, "cancelled")
        self.reject(self.room.snapshot, self.a)
        self.reject(self.room.publish, self.b, True)
