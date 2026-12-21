import test from 'node:test';
import assert from 'node:assert/strict';
import {socketKeyFromLine} from '../syndicateDirect.js';

test('direct-play socket authentication extracts the complete key',()=>{
 const key='0123456789abcdef0123456789abcdef';
 assert.equal(socketKeyFromLine('SYNDICATE '+key+'\\n'),key);
});

test('direct-play socket authentication rejects missing or malformed prefixes',()=>{
 assert.equal(socketKeyFromLine(''), '');
 assert.equal(socketKeyFromLine('SYNDICATE'), '');
 assert.equal(socketKeyFromLine('NOTSYNDICATE 0123456789abcdef0123456789abcdef'), '');
});
