"""Offline tests for content discovery. No accounts or API keys needed."""
import json
import os
import unittest
from unittest.mock import Mock, patch

import slate


class Discovery(unittest.TestCase):
    def test_modrinth_content_filters(self):
        for kind in slate.CONTENT:
            with self.subTest(kind=kind), patch.object(slate, 'api', return_value={'hits': [], 'total_hits': 0}) as call:
                slate.search(dict(kind=kind, version='1.21.1', query='stone'))
                facets = json.loads(call.call_args.kwargs['facets'])
                self.assertIn(['project_type:' + kind], facets)
                self.assertIn(['versions:1.21.1'], facets)
                self.assertEqual(['categories:fabric'] in facets, kind == 'mod')

    def test_curseforge_discovery(self):
        for index, kind in enumerate(slate.CONTENT):
            def reply(url, params, headers, allow_redirects, **kwargs):
                self.assertFalse(allow_redirects)
                self.assertEqual(headers['x-api-key'], 'offline-fixture')
                if url == 'https://api.curseforge.com/v1/categories':
                    data = dict(data=[dict(id=i+1, slug=s) for i,s in enumerate(slate.CF_SLUGS)])
                else:
                    self.assertEqual(url, 'https://api.curseforge.com/v1/mods/search')
                    self.assertEqual(params['gameId'], 432)
                    self.assertEqual(params['classId'], index+1)
                    self.assertEqual(params['gameVersion'], '1.21.1')
                    self.assertEqual('modLoaderType' in params, kind == 'mod')
                    data = dict(data=[dict(id=42, slug='sample', name='Sample', summary='Test',
                                           downloadCount=12, authors=[dict(name='Creator')])],
                                pagination=dict(totalCount=1))
                return Mock(status_code=200, json=lambda: data)

            with self.subTest(kind=kind), patch.dict(os.environ, CURSEFORGE_API_KEY='offline-fixture'), patch.object(slate.requests, 'get', reply):
                answer = slate.search(dict(version='1.21.1', kind=kind, curse=True))
                self.assertEqual(answer['items'][0]['link'], 'https://www.curseforge.com/minecraft/'+slate.CF_SLUGS[index]+'/sample')
                self.assertNotIn('offline-fixture', str(answer))

    def test_reuse_class_mapping(self):
        result = {'data': [], 'pagination': {'totalCount': 0}}
        q = dict(version='1.21.1', kind='shader', curse=True, classIds={'shaders': 33})
        with patch.dict(os.environ, CURSEFORGE_API_KEY='offline-fixture'), patch.object(slate.requests, 'get', return_value=Mock(status_code=200, json=lambda: result)) as call:
            self.assertIsNone(slate.search(q)['classIds'])
            self.assertEqual(call.call_count, 1)
            self.assertEqual(call.call_args.kwargs['params']['classId'], 33)

    def test_provider_cooldowns(self):
        for curse in (False, True):
            for headers, expected in (({'Retry-After':'7'},7),({'X-Ratelimit-Reset':'32'},32),({},60),({'Retry-After':'bad'},60)):
                with self.subTest(curse=curse, headers=headers), patch.dict(os.environ, CURSEFORGE_API_KEY='offline-fixture'), patch.object(slate.requests, 'get', return_value=Mock(status_code=429, headers=headers)) as call:
                    with self.assertRaises(slate.SearchLimit) as error:
                        slate.search(dict(version='1.21.1', kind='mod', curse=curse))
                    self.assertEqual(error.exception.seconds, expected)
                    self.assertEqual(call.call_count, 1)

    def test_missing_key(self):
        with patch.dict(os.environ, CURSEFORGE_API_KEY=''), patch.object(slate.requests, 'get') as call:
            with self.assertRaisesRegex(slate.Problem, 'key unavailable'):
                slate.search(dict(version='1.21.1', kind='mod', curse=True))
            call.assert_not_called()


if __name__ == '__main__':
    unittest.main(verbosity=2)
