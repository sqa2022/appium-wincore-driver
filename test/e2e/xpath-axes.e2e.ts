/**
 * Keep the Calculator checks for live UIA tree shape and single/multiple result mapping.
 * XPathEvaluatorTests.cs exercises the axes, predicates and functions on a fixed tree.
 */
import assert from 'node:assert/strict';
import {after, before, describe, it} from 'node:test';

import type {Browser} from 'webdriverio';

import {createCalculatorSession, quitSession} from './helpers/session.js';

describe('XPath axes (native UIA engine)', () => {
  let driver: Browser;

  before(async () => {
    driver = await createCalculatorSession();
  });

  after(async () => {
    await quitSession(driver);
  });

  it('finds a later button under the same parent', async () => {
    const sibling = await driver.$(
      '//Button[@AutomationId="num1Button"]/following-sibling::*[@AutomationId="num2Button"]',
    );
    assert.equal(await sibling.getAttribute('AutomationId'), 'num2Button');
    assert.equal(await sibling.getTagName(), 'Button');
  });

  it('resolves the parent of a number button to the NumberPad group', async () => {
    const parent = await driver.$('//Button[@AutomationId="num1Button"]/parent::Group');
    assert.equal(await parent.getAttribute('AutomationId'), 'NumberPad');
  });

  it('returns the number buttons as direct children of NumberPad', async () => {
    const buttons = await driver.$$('//Group[@AutomationId="NumberPad"]/child::Button').getElements();
    assert.ok(buttons.length >= 10);
  });
});
