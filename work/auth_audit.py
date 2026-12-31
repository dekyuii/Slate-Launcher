"""Offline regression checks. Run using Desktop/runtime/python.exe -B path/to/auth_audit.py."""
import base64, hashlib, io, json, tempfile, unittest, uuid
from pathlib import Path
from unittest.mock import patch
from urllib.parse import urlsplit, parse_qs
import slate

CLIENT = '00000000-0000-4000-8000-000000000001'  # public test input only
REDIRECT = 'http://localhost:36471/'
MS = 'https://login.microsoftonline.com/consumers/oauth2/v2.0/'
MC = 'https://api.minecraftservices.com/'
UID = 'a' * 32

class Audit(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.q = dict(action='login', client=CLIENT, root=self.tmp.name, version='1.21.1')
        self.calls = []
        self.answer = (200, {'access_token':'fake-game'})
        self.callback = None
        self.bad_state = False
        for target, value in [
            ('requests.sessions.Session.send', self.send),
            ('webbrowser.open', self.browser),
            ('http.server.HTTPServer', self.server()),
            ('slate.emit', lambda **kw: None),
            ('slate.vault', lambda value, encrypt: value[::-1])
        ]:
            p = patch(target, value)
            p.start()
            self.addCleanup(p.stop)

    def browser(self, url):
        self.assertEqual(url.split('?')[0], MS+'authorize')
        q = parse_qs(urlsplit(url).query)
        for key, value in dict(client_id=CLIENT, redirect_uri=REDIRECT, response_type='code',
                               code_challenge_method='S256', prompt='select_account',
                               scope='XboxLive.signin offline_access').items():
            self.assertEqual(q[key], [value])
        self.challenge = q['code_challenge'][0]
        self.callback = 'wrong' if self.bad_state else q['state'][0]
        return True

    def server(self):

        test = self
        class Loopback:
            def __init__(self,address,handler):
                test.assertEqual(address, ('127.0.0.1',36471))
                self.handler = handler
            def __enter__(self): return self
            def __exit__(self,*args): pass
            def handle_request(self):
                h = object.__new__(self.handler)
                h.headers = {'Host':'localhost:36471'}
                h.server = self
                h.path = '/?code=fake-code&state='+test.callback
                h.wfile = io.BytesIO()
                h.send_response = lambda status: test.assertEqual(status,200)
                h.send_header = h.end_headers = lambda *args: None
                h.send_error = lambda status: setattr(self,'failure','callback rejected '+str(status))
                h.do_GET()
        return Loopback

    def send(self, req, **kwargs):
        self.calls.append(req.url)
        stage = 0 if len(self.calls)==1 else (len(self.calls)-2)%6
        self.assertEqual(req.method, 'GET' if stage>=4 else 'POST')
        status = 200
        if stage==0:
            self.assertEqual(req.url, MS+'token')
            data = parse_qs(req.body)
            self.assertEqual(data['client_id'],[CLIENT])
            self.assertEqual(data['scope'],['XboxLive.signin offline_access'])
            self.assertNotIn('client_secret',data)
            if len(self.calls)==1:
                self.assertEqual(data['grant_type'],['authorization_code'])
                self.assertEqual(data['redirect_uri'],[REDIRECT])
                self.assertEqual(data['code'],['fake-code'])
                digest = hashlib.sha256(data['code_verifier'][0].encode()).digest()
                self.assertEqual(base64.urlsafe_b64encode(digest).decode().rstrip('='),self.challenge)
            else:
                self.assertEqual(data['grant_type'],['refresh_token'])
                self.assertEqual(data['refresh_token'],['fake-refresh'])
            body = dict(access_token='fake-ms',refresh_token='fake-refresh')
        elif stage==1:
            self.assertEqual(req.url,'https://user.auth.xboxlive.com/user/authenticate')
            self.assertEqual(json.loads(req.body),dict(Properties=dict(AuthMethod='RPS',
                SiteName='user.auth.xboxlive.com',RpsTicket='d=fake-ms'),
                RelyingParty='http://auth.xboxlive.com',TokenType='JWT'))
            body = dict(Token='fake-xbl',DisplayClaims=dict(xui=[dict(uhs='xsts-hash')]))
        elif stage==2:
            self.assertEqual(req.url,'https://xsts.auth.xboxlive.com/xsts/authorize')
            self.assertEqual(json.loads(req.body),dict(Properties=dict(SandboxId='RETAIL',
                UserTokens=['fake-xbl']),RelyingParty='rp://api.minecraftservices.com/',TokenType='JWT'))
            body = dict(Token='fake-xsts',DisplayClaims=dict(xui=[dict(uhs='xsts-hash')]))
        elif stage==3:
            self.assertEqual(req.url,MC+'authentication/login_with_xbox')
            self.assertEqual(req.headers['Content-Type'],'application/json')
            self.assertEqual(json.loads(req.body),{'identityToken':'XBL3.0 x=xsts-hash;fake-xsts'})
            self.assertFalse(kwargs['allow_redirects'])
            status,body = self.answer
        elif stage==4:
            self.assertEqual(req.url,MC+'entitlements/mcstore')
            self.assertEqual(req.headers['Authorization'],'Bearer fake-game')
            body=dict(items=[dict(name='game_minecraft')])
        else:
            self.assertEqual(req.url,MC+'minecraft/profile')
            self.assertEqual(req.headers['Authorization'],'Bearer fake-game')
            body = dict(id=UID,name='Test')
        response = slate.requests.Response()
        response.status_code = status
        response._content = json.dumps(body).encode()
        return response

    def test_login_and_refresh(self):
        self.assertEqual(slate.run(self.q),dict(id=UID,title='Test'))
        self.assertEqual(slate.login(dict(self.q,action='launch',account=UID),self.root)['id'],UID)
        self.assertEqual(len(self.calls),13)

    def test_wrong_state(self):
        self.bad_state = True
        with self.assertRaisesRegex(slate.Problem,'callback rejected 400'): slate.run(self.q)
        self.assertFalse(self.calls)

    def test_invalid_client(self):
        with self.assertRaises(slate.Problem): slate.run(dict(self.q,client=str(uuid.UUID(int=0))))
        self.assertIsNone(self.callback)
        self.assertFalse(self.calls)

    def failure(self,status,body,reason):
        self.answer = status,body
        with self.assertRaises(slate.Problem) as err: slate.run(self.q)
        msg = str(err.exception)
        self.assertIn(str(status),msg)
        self.assertIn(reason,msg)
        self.assertNotIn('fake-',msg)
        self.assertEqual(len(self.calls),5)
        self.assertFalse(list(self.root.iterdir()))

    def test_registration(self):
        self.failure(403,dict(errorMessage='Invalid app registration, see https://aka.ms/AppRegInfo',debug='fake-secret'),'Invalid app registration')

    def test_other_forbidden(self):
        self.failure(403,dict(error='Forbidden',debug='fake-secret'),'Forbidden')

    def test_rate_limit(self):
        self.failure(429,{},'Rate limited')

    def test_unavailable(self):
        self.failure(503,{},'Service rejected request')

if __name__ == '__main__':
    unittest.main(verbosity=2)

