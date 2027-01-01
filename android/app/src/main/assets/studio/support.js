const byId = id => document.getElementById(id);
const categories = ['usage', 'diagnostics', 'performance'];

export function setupSupport(bridge) {
  if (!bridge?.getSupport) return;
  const status = byId('feedback-status');
  const feedback = byId('feedback');
  const send = byId('send-feedback');
  const subject = byId('feedback-subject');
  const message = byId('feedback-message');
  const email = byId('feedback-email');
  const kind = byId('feedback-kind');
  const details = byId('feedback-details');
  const privacy = byId('privacy-status');
  let state;
  function refresh(value) {
    state = JSON.parse(value);
    for (const id of categories) {
      const input = byId(id);
      input.checked = state[id] === true;
      input.disabled = !state.available && !input.checked;
    }
    privacy.classList.toggle('error', !!state.saveFailed);
    privacy.textContent = state.saveFailed ?
      'Couldn’t save this change. Reports you turned off stop now. Previous settings may return after restart.' :
      state.available ? 'Choose what to share with ' + (state.destination || 'Moss') + '. Each report includes Android and the Moss version. Turn off a report to clear its unsent counts.' :
      'Reporting is unavailable in this build. Moss collects and sends no reports. You can turn off saved choices.';
  }
  try { refresh(bridge.getSupport()); }
  catch { return; }
  document.querySelector('[data-panel=about]').hidden = false;
  byId('privacy').hidden = feedback.hidden = false;
  byId('show-privacy').onclick = () => byId('privacy').focus();
  byId('feedback-help').textContent = state.available ?
    'Send a message to the Moss developer or prepare an email. Leave out sensitive information.' :
    'In this build, open a draft in your email app or copy it to send later. Leave out sensitive information.';
  send.hidden = !state.available;
  details.closest('label').hidden = !state.osMajor;
  byId('feedback-preview').textContent = 'Moss ' + state.version + ' · Android ' + state.osMajor + ' · 2D';

  for (const id of categories) byId(id).onchange = event => {
    try { refresh(bridge.setConsent(id, event.target.checked)); }
    catch {
      event.target.checked = state[id] === true;
      privacy.textContent = 'Couldn’t change this setting. Please try again.';
      privacy.classList.add('error');
    }
  };

  const results = {
    saved:'Feedback received. Thank you!',
    failed:'Couldn’t confirm delivery. Retry this draft or use email.',
    invalid:'Check the subject, message and reply email.',
    draft:'Review and send the draft in your email app.',
    copied:'Draft and recipient copied. Paste them into your email app.',
    noMail:'No email app available. Copy your draft instead.',
    noCopy:'Couldn’t copy this draft. Try your email app.',
  };
  function report(text, error = false) {
    status.textContent = text;
    status.classList.toggle('error', error);
    status.scrollIntoView({block:'nearest'});
  }
  function busy(value) {
    for (const field of feedback.querySelectorAll('input,select,textarea,.feedback-actions button')) field.disabled = value;
  }
  window.mossFeedback = result => {
    busy(false);
    if (result === 'saved') {
      subject.value = message.value = email.value = '';
      details.checked = false;
      kind.selectedIndex = 0;
    }
    send.textContent = result === 'failed' ? 'Retry feedback' : 'Send feedback';
    report(results[result] || results.failed, ['failed','invalid','noMail','noCopy'].includes(result));
  };
  feedback.oninput = () => {
    status.textContent = '';
    send.textContent = 'Send feedback';
  };
  function submit(action) {
    if (!subject.value.trim() || !message.value.trim())
      return report('Enter a subject and message first.', true);
    if (!email.validity.valid)
      return report('Enter a valid reply email or leave it blank.', true);
    busy(true);
    report(action === 'send' ? 'Sending…' : 'Preparing draft…');
    try {
      bridge.feedback(action, kind.value, subject.value.trim(), message.value.trim(),
        email.value.trim(), details.checked);
    } catch { window.mossFeedback('failed'); }
  }
  for (const action of ['send','email','copy']) byId(action + '-feedback').onclick = () => submit(action);

  // Measure navigation to Studio's first visible frame only with prior consent.
  const measure = state.available && state.performance;
  return {
    opened() {
      if (state.available && (state.usage || measure))
        bridge.studioReady(measure && state.performance ? performance.now() : -1);
    },
    yarn() { if (state.available && state.usage) bridge.yarnThrown(); },
  };
}
