"""Independent, owner-issued community credentials; no Steam ticket processing."""
import hashlib, re, secrets, time
NAME = re.compile(r'[A-Za-z0-9 _-]{1,24}')
TOKEN = re.compile(r'[A-Za-z0-9_-]{43}')
def digest(value):
    if not isinstance(value,str) or not TOKEN.fullmatch(value):
        return None
    return hashlib.sha256(value.encode('ascii')).digest()

class CommunityAuth:
    def __init__(self, ttl=1800, clock=time.monotonic):
        if not 1 <= ttl <= 3600: raise ValueError('invalid lifetime')
        self.ttl, self.clock = ttl, clock
        self.invites, self.sessions = {}, {}
    def prune(self):
        now=self.clock()
        for table in (self.invites,self.sessions):
            for k in [k for k,v in table.items() if v[1]<=now]: del table[k]
    def invite(self, name, lifetime=600):
        if not isinstance(name,str) or not NAME.fullmatch(name): raise ValueError('invalid name')
        if not 1<=lifetime<=3600: raise ValueError('invalid lifetime')
        self.prune()
        if len(self.invites)>=128: raise ValueError('invite capacity')
        token=secrets.token_urlsafe(32)
        self.invites[digest(token)]=(name,self.clock()+lifetime)
        return token
    def exchange(self, invite):
        self.prune()
        k=digest(invite)
        if k not in self.invites or len(self.sessions)>=256: raise ValueError('enrollment rejected')
        name,_=self.invites.pop(k)
        token=secrets.token_urlsafe(32)
        self.sessions[digest(token)]=(name,self.clock()+self.ttl)
        return {'type':'community-session','token':token,'name':name,'expires_in':self.ttl}
    def permits(self, message):
        self.prune()
        entry=self.sessions.get(digest(message.get('token')))
        if entry is None: return False
        if message.get('type')=='join': return message.get('name')==entry[0]
        return message.get('type') in ('sessions','cloth-put','cloth-get','sport-put','sport-get')
    def revoke(self, token):
        self.sessions.pop(digest(token),None)
