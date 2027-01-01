import assert from 'node:assert/strict';
import {test} from 'node:test';
import {setupSupport} from '../app/src/main/assets/studio/support.js';

function studio(t, available, consent = {}) {
  const fields = new Map();
  const field = id => {
    if (!fields.has(id)) fields.set(id, {
      value:'', checked:false, validity:{valid:true}, classList:{toggle(){}, add(){}},
      closest:() => field('details-label'), scrollIntoView(){}, querySelectorAll:() => [],
    });
    return fields.get(id);
  };
  globalThis.document = {getElementById:field, querySelector:field};
  globalThis.window = {};
  t.after(() => { delete globalThis.document; delete globalThis.window; });
  const calls = [];
  const state = {available, usage:false, diagnostics:false, performance:false, ...consent,
    version:'1.1.0', osMajor:14};
  const support = setupSupport({
    getSupport:() => JSON.stringify(state),
    setConsent(id, on) { state[id] = on; return JSON.stringify(state); },
    feedback(...args) { calls.push(args); },
    studioReady(value) { calls.push(['opened',value]); },
    yarnThrown() { calls.push(['yarn']); },
  });
  return {field, calls, support};
}

test('offline build offers a user-initiated draft and never records activity', t => {
  const {field, calls, support} = studio(t, false);
  support.opened();
  support.yarn();
  assert.ok(field('send-feedback').hidden);
  for (const key of ['usage','diagnostics','performance']) assert.ok(field(key).disabled);
  field('email-feedback').onclick();
  assert.match(field('feedback-status').textContent, /subject and message/);
  assert.deepEqual(calls, []);
  field('feedback-kind').value = 'bug';
  field('feedback-subject').value = ' Test ';
  field('feedback-message').value = 'Example';
  field('copy-feedback').onclick();
  assert.deepEqual(calls, [['copy','bug','Test','Example','',false]]);
});

test('feedback delivery stays independent of optional reports and keeps failed drafts', t => {
  const {field, calls, support} = studio(t, true, {destination: 'https://reports.example.org'});
  assert.match(field('privacy-status').textContent, /https:\/\/reports\.example\.org/);
  support.opened();
  support.yarn();
  assert.deepEqual(calls, []);
  field('feedback-kind').value = 'question';
  field('feedback-subject').value = 'Help';
  field('feedback-message').value = 'Example';
  field('feedback-details').checked = true;
  field('send-feedback').onclick();
  window.mossFeedback('failed');
  assert.equal(field('feedback-message').value, 'Example');
  field('send-feedback').onclick();
  assert.deepEqual(calls[0], ['send','question','Help','Example','',true]);
  assert.deepEqual(calls[1], calls[0]);
  window.mossFeedback('saved');
  assert.equal(field('feedback-message').value, '');
  assert.equal(field('feedback-details').checked, false);
});

test('performance and usage only call the bridge with active consent', t => {
  const {field, calls, support} = studio(t, true, {performance:true});
  support.opened();
  support.yarn();
  assert.equal(calls.length, 1);
  assert.equal(calls[0][0], 'opened');
  assert.ok(calls[0][1] >= 0);
  field('usage').onchange({target:{checked:true}});
  support.yarn();
  field('usage').onchange({target:{checked:false}});
  support.yarn();
  assert.deepEqual(calls.slice(1), [['yarn']]);
  assert.equal(field('performance').checked, true);
  assert.equal(field('diagnostics').checked, false);
});
