import path from 'node:path';

export function normalizeSceneryName(scenery) {
  const normalized = String(scenery ?? '')
    .trim()
    .replace(/\\/g, '/');
  if (!normalized) return '';
  return path.posix.basename(normalized).toLowerCase();
}

export class RoomManager {
  constructor() {
    this.rooms = new Map(); // sceneryKey -> Map<playerId, session>
    this.players = new Map(); // playerId -> session
    this.chatLogs = new Map(); // sceneryKey -> Array<{ time, login, text }>
  }

  join(session) {
    const sceneryKey = normalizeSceneryName(session.scenery);
    if (!sceneryKey) {
      throw new Error('Brak nazwy scenerii.');
    }
    session.sceneryKey = sceneryKey;

    if (!this.rooms.has(sceneryKey)) {
      this.rooms.set(sceneryKey, new Map());
      this.chatLogs.set(sceneryKey, []);
    }
    const room = this.rooms.get(sceneryKey);
    room.set(session.id, session);
    this.players.set(session.id, session);
    return room;
  }

  leave(playerId) {
    const session = this.players.get(playerId);
    if (!session) return null;

    this.players.delete(playerId);
    const room = this.rooms.get(session.sceneryKey);
    if (room) {
      room.delete(playerId);
      if (room.size === 0) {
        this.rooms.delete(session.sceneryKey);
        this.chatLogs.delete(session.sceneryKey);
      }
    }
    return session;
  }

  appendChat(sceneryKey, entry) {
    const log = this.chatLogs.get(sceneryKey);
    if (!log) return;
    log.push(entry);
    if (log.length > 500) {
      log.shift();
    }
  }

  getRoomPlayers(sceneryKey, excludePlayerId = null) {
    const room = this.rooms.get(sceneryKey);
    if (!room) return [];
    const list = [];
    for (const [id, session] of room.entries()) {
      if (id !== excludePlayerId) {
        list.push(session);
      }
    }
    return list;
  }

  broadcast(sceneryKey, payload, excludePlayerId = null) {
    const room = this.rooms.get(sceneryKey);
    if (!room) return;
    const raw = typeof payload === 'string' ? payload : JSON.stringify(payload);
    for (const [id, session] of room.entries()) {
      if (id === excludePlayerId) continue;
      if (session.ws.readyState === 1) {
        session.ws.send(raw);
      }
    }
  }

  findByAccountId(accountId) {
    const matches = [];
    for (const session of this.players.values()) {
      if (session.accountId === accountId) {
        matches.push(session);
      }
    }
    return matches;
  }

  findByLogin(login) {
    const needle = String(login ?? '').trim().toLowerCase();
    const matches = [];
    for (const session of this.players.values()) {
      if (session.login.toLowerCase() === needle) {
        matches.push(session);
      }
    }
    return matches;
  }

  kickPlayer(playerId, reason = 'Rozłączono przez administratora.') {
    const session = this.players.get(playerId);
    if (!session) return false;

    try {
      if (session.ws.readyState === 1) {
        session.ws.send(JSON.stringify({ type: 'kicked', reason }));
      }
      session.ws.close(4003, reason);
    } catch {
      try {
        session.ws.terminate();
      } catch {
        // ignore
      }
    }

    const removed = this.leave(playerId);
    if (removed) {
      this.broadcast(
        removed.sceneryKey,
        { type: 'player_left', playerId: removed.id, login: removed.login },
        removed.id
      );
    }
    return true;
  }

  getStatus() {
    const rooms = [];
    for (const [scenery, room] of this.rooms.entries()) {
      const players = [];
      for (const session of room.values()) {
        const lead = Array.isArray(session.state) && session.state.length > 0 ? session.state[0] : null;
        const consistDesc = Array.isArray(session.consist)
          ? session.consist.map((v) => v.typename || v.basedir || '?').join(' + ')
          : '';
        players.push({
          id: session.id,
          login: session.login,
          email: session.email,
          ip: session.ip,
          scenery: session.sceneryKey,
          connectedAt: session.connectedAt,
          lastUpdateAt: session.lastUpdateAt,
          consist: consistDesc,
          vehicleCount: Array.isArray(session.consist) ? session.consist.length : 0,
          speedKmh: lead ? Number((lead.vel ?? 0).toFixed(1)) : 0,
          pos: lead ? lead.pos : null,
        });
      }
      rooms.push({
        scenery,
        playerCount: players.length,
        players,
        chatLog: this.chatLogs.get(scenery) ?? [],
      });
    }
    return {
      totalPlayers: this.players.size,
      totalRooms: this.rooms.size,
      rooms,
    };
  }
}
