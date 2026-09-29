const fs = require('fs');
const path = require('path');

const projectRoot = path.resolve(__dirname, '..');
const outputRoot = path.join(projectRoot, 'research', 'gen5-9-sprites');
const relative = path.relative(projectRoot, outputRoot);
if (relative.startsWith('..') || path.isAbsolute(relative)) throw new Error('Output escaped the project');

const source = {
  pokeapi: 'fb3512817b9c3f46952b3f89e82645e77bdcaf49',
  pmd: '53e446556fbe5b63b503da41b38db1ae7a795a5a'
};
const pokemonRaw = `https://raw.githubusercontent.com/PokeAPI/sprites/${source.pokeapi}/sprites/pokemon`;
const pmdRaw = `https://raw.githubusercontent.com/PMDCollab/SpriteCollab/${source.pmd}/sprite`;
const generation = id => id <= 649 ? 5 : id <= 721 ? 6 : id <= 809 ? 7 : id <= 905 ? 8 : 9;
const pad = id => String(id).padStart(4, '0');
const ensure = file => fs.mkdirSync(path.dirname(file), { recursive: true });
const queue = [];
const status = new Map();
let completed = 0;
let bytes = 0;

async function fetchRetry(url) {
  for (let attempt = 0; attempt < 4; attempt++) {
    try {
      const response = await fetch(url, { signal: AbortSignal.timeout(30000) });
      if (response.status === 404) return { state: 'missing' };
      if (response.ok) return { state: 'present', data: Buffer.from(await response.arrayBuffer()) };
      if (response.status < 500 && response.status !== 429) return { state: 'error', detail: `HTTP ${response.status}` };
    } catch (error) {
      if (attempt === 3) return { state: 'error', detail: error.message };
    }
    await new Promise(resolve => setTimeout(resolve, 500 * (attempt + 1)));
  }
  return { state: 'error', detail: 'retry limit' };
}

function add(key, url, file) {
  queue.push({ key, url, file });
}

async function runJobs(jobs, workers = 16) {
  let next = 0;
  await Promise.all(Array.from({ length: workers }, async () => {
    while (next < jobs.length) {
      const job = jobs[next++];
      if (fs.existsSync(job.file) && fs.statSync(job.file).size > 0) {
        status.set(job.key, 'present');
      } else {
        const result = await fetchRetry(job.url);
        status.set(job.key, result.state);
        if (result.state === 'present') {
          ensure(job.file);
          fs.writeFileSync(job.file, result.data);
          bytes += result.data.length;
        } else if (result.state === 'error') {
          console.error(`ERROR ${job.key}: ${result.detail}`);
        }
      }
      completed++;
      if (completed % 250 === 0 || completed === jobs.length) {
        console.log(`Checked ${completed}/${jobs.length}; downloaded ${Math.round(bytes / 1048576)} MiB`);
      }
    }
  }));
}

function get(key) { return status.get(key) || 'not-checked'; }
function available(key) { return get(key) === 'present'; }

(async () => {
  fs.mkdirSync(outputRoot, { recursive: true });
  const namesResponse = await fetchRetry('https://raw.githubusercontent.com/PokeAPI/pokeapi/master/data/v2/csv/pokemon_species.csv');
  if (namesResponse.state !== 'present') throw new Error('Cannot load species names');
  const names = new Map();
  for (const line of namesResponse.data.toString('utf8').split(/\r?\n/).slice(1)) {
    const fields = line.split(',');
    if (fields.length > 1) names.set(Number(fields[0]), fields[1]);
  }

  const species = [];
  for (let id = 494; id <= 1025; id++) {
    const gen = generation(id);
    const folder = `gen${gen}/${pad(id)}`;
    const basePmd = `${pmdRaw}/${pad(id)}`;
    const battleBase = id <= 649
      ? `${pokemonRaw}/versions/generation-v/black-white/animated`
      : `${pokemonRaw}/other/showdown`;
    const pmdFiles = ['Idle-Anim.png', 'Walk-Anim.png', 'AnimData.xml'];
    for (const variant of ['normal', 'shiny']) {
      const remote = variant === 'normal' ? basePmd : `${basePmd}/0000/0001`;
      for (const filename of pmdFiles) {
        add(`${id}:pmd:${variant}:${filename}`, `${remote}/${filename}`,
          path.join(outputRoot, 'pmd', folder, variant, filename));
      }
      const battleUrl = variant === 'normal'
        ? `${battleBase}/${id}.gif` : `${battleBase}/shiny/${id}.gif`;
      add(`${id}:battle:${variant}`, battleUrl,
        path.join(outputRoot, 'battle', folder, `${variant}.gif`));
    }
    species.push({ id, name: names.get(id) || '', generation: gen });
  }

  console.log(`Checking ${queue.length} PMD sheets/XML and battle GIFs for ${species.length} Pokémon`);
  await runJobs(queue);
  const fallbackJobs = [];
  for (const item of species) {
    for (const variant of ['normal', 'shiny']) {
      if (available(`${item.id}:battle:${variant}`)) continue;
      const url = variant === 'normal'
        ? `${pokemonRaw}/other/home/${item.id}.png`
        : `${pokemonRaw}/other/home/shiny/${item.id}.png`;
      fallbackJobs.push({
        key: `${item.id}:home:${variant}`,
        url,
        file: path.join(outputRoot, 'home-fallback', `gen${item.generation}`, pad(item.id), `${variant}.png`)
      });
    }
  }
  if (fallbackJobs.length) {
    console.log(`Checking ${fallbackJobs.length} HOME PNG fallbacks`);
    await runJobs(fallbackJobs);
  }

  const legalFiles = [
    ['PokeAPI-LICENCE.txt', `https://raw.githubusercontent.com/PokeAPI/sprites/${source.pokeapi}/LICENCE.txt`],
    ['SpriteCollab-LICENSE.md', `https://raw.githubusercontent.com/PMDCollab/SpriteCollab/${source.pmd}/LICENSE.md`],
    ['SpriteCollab-credit_names.txt', `https://raw.githubusercontent.com/PMDCollab/SpriteCollab/${source.pmd}/credit_names.txt`]
  ];
  for (const [filename, url] of legalFiles) {
    const result = await fetchRetry(url);
    if (result.state === 'present') {
      const file = path.join(outputRoot, 'licenses', filename);
      ensure(file);
      fs.writeFileSync(file, result.data);
    }
  }

  const records = species.map(item => {
    const pmd = {};
    const battle = {};
    const homeFallback = {};
    for (const variant of ['normal', 'shiny']) {
      pmd[variant] = Object.fromEntries(
        ['Idle-Anim.png', 'Walk-Anim.png', 'AnimData.xml'].map(filename =>
          [filename, get(`${item.id}:pmd:${variant}:${filename}`)]));
      battle[variant] = get(`${item.id}:battle:${variant}`);
      homeFallback[variant] = get(`${item.id}:home:${variant}`);
    }
    const pmdComplete = variant =>
      Object.values(pmd[variant]).every(value => value === 'present');
    return {
      ...item, pmd, battle, homeFallback,
      pmdReady: { normal: pmdComplete('normal'), shiny: pmdComplete('shiny') },
      displayReady: {
        normal: pmdComplete('normal') || battle.normal === 'present' || homeFallback.normal === 'present',
        shiny: pmdComplete('shiny') || battle.shiny === 'present' || homeFallback.shiny === 'present'
      }
    };
  });

  const counts = {};
  for (let gen = 5; gen <= 9; gen++) {
    const rows = records.filter(item => item.generation === gen);
    counts[gen] = {
      total: rows.length,
      pmdNormal: rows.filter(item => item.pmdReady.normal).length,
      pmdShiny: rows.filter(item => item.pmdReady.shiny).length,
      pmdBoth: rows.filter(item => item.pmdReady.normal && item.pmdReady.shiny).length,
      battleNormal: rows.filter(item => item.battle.normal === 'present').length,
      battleShiny: rows.filter(item => item.battle.shiny === 'present').length,
      fallbackNormal: rows.filter(item => item.homeFallback.normal === 'present').length,
      fallbackShiny: rows.filter(item => item.homeFallback.shiny === 'present').length
    };
  }

  const manifest = {
    generatedAt: new Date().toISOString(),
    scope: 'National Pokédex base species 494-1025 only; forms not audited',
    source,
    notes: [
      'PMD means source PNG animation sheets plus AnimData.xml, not Pokechi-ready GIFs.',
      'Battle GIFs are front battle animations, not walking animations.',
      'HOME PNGs were downloaded only when the corresponding battle GIF was missing.',
      'present means downloaded and nonempty; missing means HTTP 404; error means network/server failure.'
    ],
    counts, records
  };
  fs.writeFileSync(path.join(outputRoot, 'manifest.json'), JSON.stringify(manifest, null, 2) + '\n');

  const label = value => value === 'present' ? '확보' : value === 'missing' ? '없음' : value === 'error' ? '오류' : '미조사';
  const inventory = [
    '# 5–9세대 종별 자산 현황',
    '',
    'PMD는 Idle/Walk PNG와 AnimData.xml이 모두 있을 때만 확보로 표시합니다. 배틀 GIF와 HOME 정지 PNG는 별개의 대체 자산입니다.',
    ''
  ];
  for (let gen = 5; gen <= 9; gen++) {
    inventory.push(`## ${gen}세대`, '', '| 번호 | 영문명 | PMD 일반 | PMD 이로치 | 배틀 GIF 일반 | 배틀 GIF 이로치 | HOME 일반 | HOME 이로치 |', '|---:|---|---|---|---|---|---|---|');
    for (const item of records.filter(row => row.generation === gen)) {
      inventory.push(`| #${item.id} | ${item.name} | ${item.pmdReady.normal ? '확보' : '없음'} | ${item.pmdReady.shiny ? '확보' : '없음'} | ${label(item.battle.normal)} | ${label(item.battle.shiny)} | ${label(item.homeFallback.normal)} | ${label(item.homeFallback.shiny)} |`);
    }
    inventory.push('');
  }
  fs.writeFileSync(path.join(outputRoot, 'AVAILABILITY.md'), inventory.join('\n'));

  const summary = [
    '# 5–9세대 스프라이트 자산 조사',
    '',
    '기본 종 494–1025번만 대상입니다. 폼·성별 차이는 아직 조사하지 않았습니다.',
    'PMD 자산은 Idle/Walk PNG 시트와 AnimData.xml까지 모두 받은 경우만 확보로 셉니다.',
    '배틀 GIF는 걷기 애니메이션이 아닙니다. HOME PNG는 배틀 GIF가 없는 경우에만 받았습니다.',
    '전체 532종의 종별 확보·빈칸 현황은 [AVAILABILITY.md](AVAILABILITY.md)에 있습니다.',
    '',
    '| 세대 | 기본 종 | PMD 일반 | PMD 이로치 | PMD 둘 다 | 배틀 GIF 일반 | 배틀 GIF 이로치 | HOME 대체 일반/이로치 |',
    '|---|---:|---:|---:|---:|---:|---:|---:|',
    ...Object.entries(counts).map(([gen, count]) =>
      `| ${gen} | ${count.total} | ${count.pmdNormal} | ${count.pmdShiny} | ${count.pmdBoth} | ${count.battleNormal} | ${count.battleShiny} | ${count.fallbackNormal}/${count.fallbackShiny} |`),
    '',
    '## PMD 대기·걷기 일반 또는 이로치가 비어 있는 기본 종',
    ''
  ];
  for (let gen = 5; gen <= 9; gen++) {
    const rows = records.filter(item => item.generation === gen && (!item.pmdReady.normal || !item.pmdReady.shiny));
    summary.push(`### ${gen}세대 (${rows.length}종)`, '');
    summary.push(rows.length
      ? rows.map(item => `#${item.id} ${item.name}: ${!item.pmdReady.normal ? '일반 ' : ''}${!item.pmdReady.shiny ? '이로치' : ''}`.trim()).join(', ')
      : '없음');
    summary.push('');
  }
  summary.push('## 출처·배포 주의', '',
    `PokéAPI/sprites commit: ${source.pokeapi}`,
    `SpriteCollab commit: ${source.pmd}`,
    '라이선스 사본은 licenses/에 있습니다. 저장소의 공개 여부가 포켓몬 이미지의 자유로운 재배포 권한을 뜻하지는 않습니다.',
    '이 조사 폴더는 앱의 assets/ 밖에 있어 현재 설치 파일에 포함되지 않습니다.',
    '');
  fs.writeFileSync(path.join(outputRoot, 'SUMMARY.md'), summary.join('\n'));
  console.log('Finished:', path.join(outputRoot, 'SUMMARY.md'));
  console.log(JSON.stringify(counts));
})().catch(error => { console.error(error); process.exit(1); });
