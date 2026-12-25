import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readStory } from '../lib/run-story.js';

test('keeps what happened, and drops what makes no sense', () => {
  const story = readStory({ outcome: 'sunk', story: {
    log: ['12|hit|Rock|8', '13|dance|Rock|8', 'x|card|Moonbeam|2', '14|hit||8', '15|zone', 7, null, '16|boss|<b>Queen|-3'], light: [100, 'no', -4, 5000], lightEvery: 0,
    abilities: ['Lantern Flare 12', 'Starcall', 'x '.repeat(50) + '3'], fps: 60, fpsLow: 90, quality: 9, heat: 2, input: 'Touch', dashes: 3, blocked: 1e12, gpu: 'x'.repeat(200),
  } });
  assert.deepEqual(story.log, [[12, 'hit', 'Rock', 8], [0, 'card', 'Moonbeam', 2], [16, 'boss', '<b>Queen', 0]]);
  assert.deepEqual([story.light, story.every, story.abilities], [[100, 0, 0, 1000], 1, [['Lantern Flare', 12]]]);
  assert.deepEqual([story.fps, story.low, story.quality, story.heat, story.blocked, story.gpu.length, 'left' in story], [60, 60, 2, 2, 100_000, 64, false]);
});

test('no story is no story', () => {
  for (const body of [{}, { story: null }, { story: 'x' }, { story: [] }, { story: { log: [], light: [], lightEvery: 5, abilities: [], fps: 0, input: '' } }]) assert.equal(readStory({ outcome: 'left', ...body }), null);
  assert.deepEqual(readStory({ outcome: 'left', leftBy: 'crash' }), { left: 'crash' });
  assert.equal(readStory({ outcome: 'sunk', leftBy: 'crash' }), null);
  assert.equal(readStory({ outcome: 'left', leftBy: 'boredom' }), null);
});

test('a flood is cut short', () => {
  assert.equal(readStory({ story: { log: Array(5000).fill('1|hit|Rock|1') } }).log.length, 160);
});
