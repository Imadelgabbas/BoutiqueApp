const database = db.getSiblingDB("BoutiqueDevOps");
database.createUser({
  user: "boutique",
  pwd: process.env.BOUTIQUE_DB_PASSWORD,
  roles: [{ role: "readWrite", db: database.getName() }]
});
