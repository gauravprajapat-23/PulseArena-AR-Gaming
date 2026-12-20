"""Offline AR-P08 design exercise. One authority, one room, one round.

The harness controls authentication, the clock and moderation. Object handles
stand in for already authenticated sessions. Nothing is serialized or hosted.
"""
from dataclasses import dataclass


def require(condition):
    if not condition:
        raise ValueError("rejected")


@dataclass
class Member:
    ready: bool = False
    resume_until: int = 0
    sequence: int = 0
    next_hit: int = 0


class Room:
    CAPACITY = 4
    GRACE_MS = 10_000
    TARGETS = 20

    def __init__(self):
        self.now = 0
        self.region = self.owner = None
        self.phase = "empty"
        self.deadline = self.hits = 0
        self._sessions = {}
        self._invites = {}
        self._members = {}
        self._aliases = {}
        self._scores = {}
        self._reports = set()
        self._blocked = set()
        self._alias_number = 0

    def authenticate(self, account):
        """Harness only. A fresh login supersedes the previous session."""
        require(type(account) is str and account and account not in self._blocked)
        member = self._members.get(account)
        if member:
            member.ready = False
            if self.phase == "playing" and not member.resume_until:
                member.resume_until = self.now + self.GRACE_MS
        self._revoke(account)
        session = object()
        self._sessions[session] = account, self.now + 180_000
        return session

    def _revoke(self, account):
        for token, (user, _) in list(self._sessions.items()):
            if user == account:
                del self._sessions[token]

    def _user(self, session):
        require(type(session) is object and session in self._sessions)
        user, expiry = self._sessions[session]
        require(self.now < expiry)
        return user

    def _active(self, session):
        user = self._user(session)
        require(user in self._members and not self._members[user].resume_until)
        return self._members[user]

    def advance(self, ms):
        """Harness only. Deadlines use authority time and expire inclusively."""
        require(type(ms) is int and ms >= 0)
        self.now += ms
        for user, (_, expiry) in list(self._invites.items()):
            if self.now >= expiry:
                del self._invites[user]
        for token, (user, expiry) in list(self._sessions.items()):
            if self.now >= expiry:
                del self._sessions[token]
                if user in self._members:
                    self._close("expired")
        if self.phase in ("lobby", "playing"):
            if self.now >= self.deadline or any(
                m.resume_until and self.now >= m.resume_until for m in self._members.values()
            ):
                self._close("expired")

    def _close(self, phase):
        self.phase = phase
        self.owner = None
        self._invites.clear()
        self._members.clear()

    def create(self, session, region):
        user = self._user(session)
        require(self.phase == "empty" and region in ("asia", "europe"))
        self.owner, self.region = user, region
        self._members[user] = Member()
        self.phase, self.deadline = "lobby", self.now + 60_000

    def invite(self, session, account):
        require(self.phase == "lobby" and self._user(session) == self.owner)
        require(type(account) is str and account and account not in self._blocked)
        require(account not in self._members and len(self._members) < self.CAPACITY)
        require(account in self._invites or len(self._invites) < self.CAPACITY - 1)
        token = object()
        self._invites[account] = token, self.now + 30_000
        return token

    def join(self, session, token, region):
        user = self._user(session)
        require(self.phase == "lobby" and region == self.region and user in self._invites)
        expected, expiry = self._invites[user]
        require(token is expected and self.now < expiry and len(self._members) < self.CAPACITY)
        del self._invites[user]
        self._members[user] = Member()

    def ready(self, session, safe):
        require(type(safe) is bool)
        self._active(session).ready = safe

    def start(self, session):
        require(self.phase == "lobby" and self._user(session) == self.owner)
        require(len(self._members) >= 2 and all(m.ready for m in self._members.values()))
        self._invites.clear()
        self.phase, self.deadline = "playing", self.now + 90_000

    def disconnect(self, session):
        require(self.phase == "playing")
        member = self._active(session)
        member.ready = False
        member.resume_until = self.now + self.GRACE_MS
        del self._sessions[session]

    def resume(self, session):
        user = self._user(session)
        require(self.phase == "playing" and user in self._members)
        member = self._members[user]
        require(self.now < member.resume_until)
        member.resume_until = 0
        return self.snapshot(session)

    def snapshot(self, session):
        member = self._active(session)
        require(self.phase == "playing")
        return {"wave": self.hits // 4 + 1, "target": self.hits + 1,
                "sequence": member.sequence + 1, "remaining_ms": self.deadline - self.now}

    def hit(self, session, sequence, target):
        member = self._active(session)
        require(self.phase == "playing" and all(m.ready for m in self._members.values()))
        require(type(sequence) is int and sequence == member.sequence + 1)
        require(type(target) is int and target == self.hits + 1 and self.now >= member.next_hit)
        member.sequence = sequence
        member.next_hit = self.now + 400
        self.hits += 1
        if self.hits == self.TARGETS:
            if all(m.sequence for m in self._members.values()):
                for user, participant in self._members.items():
                    if user in self._aliases:
                        self._scores[user] = 100 * participant.sequence
            self._close("cleared")

    def publish(self, session, enabled):
        user = self._user(session)
        require(type(enabled) is bool)
        if not enabled:
            self._aliases.pop(user, None)
            self._scores.pop(user, None)
        elif user not in self._aliases:
            require(self.phase in ("empty", "lobby"))
            self._alias_number += 1
            self._aliases[user] = f"Pilot-{self._alias_number}"

    def ranking(self):
        rows = []
        for user, score in self._scores.items():
            rank = 1 + sum(other > score for other in self._scores.values())
            rows.append((rank, self._aliases[user], score))
        return sorted(rows)

    def report(self, session, alias):
        reporter = self._user(session)
        for user in self._scores:
            if user != reporter and self._aliases[user] == alias:
                self._reports.add((reporter, user))
                return
        raise ValueError("rejected")

    def _remove(self, user):
        self._revoke(user)
        self._scores.pop(user, None)
        self._aliases.pop(user, None)
        self._invites.pop(user, None)
        self._reports = {pair for pair in self._reports if user not in pair}
        if user in self._members:
            self._close("cancelled")

    def moderate(self, account):
        """Harness only. Simulate a confirmed violation after staff review."""
        require(any(subject == account for _, subject in self._reports))
        self._remove(account)
        self._blocked.add(account)

    def delete(self, session):
        self._remove(self._user(session))
